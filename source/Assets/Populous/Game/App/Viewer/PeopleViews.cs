using System;
using System.IO;
using Populous.App.Content;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Looks;
using Populous.Data.Timing;
using Populous.Presentation.Appearance;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation.Matches;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's people (plan F5.5 step 7, F5.6, F5.7): reads the appearance manifests through <see cref="ContentFile"/>,
    /// builds the catalogs from the built-in asset table, and keeps one pooled <see cref="PersonView"/> per unit of the
    /// match on screen through an <see cref="EntityViewRegistry"/> (a listener of the match's events).
    /// </summary>
    public sealed class PeopleViews : IDisposable, Populous.UI.Hud.Ports.IPortraitPort
    {
        /// <summary>Where the editor keeps the built-in asset table (loaded directly in the editor when the scene has none).</summary>
        public const string BuiltInAssetsPath = "Assets/Populous/Content/Appearance/BuiltInAppearanceAssets.asset";

        private readonly ILog _log;
        private PersonViewContext _context;
        private ViewPool<PersonView> _pool;
        private int _createdAtBind;
        private bool _visible = true;
        private Populous.Simulation.IWorldView _world;
        private readonly PersonJobs _jobs = new PersonJobs();
        private int _yawSteps;
        private float _alpha;
        private AppearanceLoader _loader;
        private PeopleAppearance _manifest;
        private MatchTribeLooks _designsShown;

        private PeopleViews(ILog log)
        {
            _log = log;
            Registry = new EntityViewRegistry(log);
        }

        /// <summary>The registry (add it to the match runner's listeners).</summary>
        public EntityViewRegistry Registry { get; }

        /// <summary>The tribes' colours and names, or null when the manifest is missing.</summary>
        public TribeAppearanceSet Tribes { get; private set; }

        /// <summary>False when the people manifest or the asset table is missing (nothing is drawn).</summary>
        public bool IsAvailable => _context != null;

        /// <summary>Why people are not drawn, or empty.</summary>
        public string Problem { get; private set; } = string.Empty;

        /// <summary>
        /// Loads the manifests and the catalogs. Never throws for missing content: <see cref="IsAvailable"/> says whether
        /// people will be drawn and <see cref="Problem"/> why not.
        /// </summary>
        public static PeopleViews Create(IAppearanceAssetSource assets, Shader shader, ILog log)
        {
            var views = new PeopleViews(log);
            if (assets == null)
            {
                views.Problem = "no appearance asset table (Populous > Import > People)";
                return views;
            }

            if (shader == null)
            {
                views.Problem = "shader Populous/EntitySpriteBatch not found";
                return views;
            }

            if (!PersonBatch.Supported && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                // A device that cannot read structured buffers in the vertex stage (headless runs still bind the views).
                views.Problem = "this graphics device cannot draw the people's batch (no structured buffers in the vertex stage)";
            }

            try
            {
                var loader = new AppearanceLoader(assets, log);
                PeopleAppearance people = BakedContentReader.ReadPeopleAppearance();
                MatchTribeLooks looks = null;
                try
                {
                    TribeColours colours = BakedContentReader.ReadTribeColours();
                    looks = TribeLookResolver.Defaults(BakedContentReader.ReadTribesAppearance(), colours);
                    views.Tribes = loader.BuildTribes(TribePalette.Of(looks, colours));
                }
                catch (FileNotFoundException)
                {
                    views.Tribes = loader.BuildTribes(null);
                }
                catch (ContentFormatException e)
                {
                    log.Warning("people", "tribe looks: " + e.Message + " (grey placeholders shown)");
                    views.Tribes = loader.BuildTribes(null);
                }

                // The default looks' shaman designs; a match with others swaps them in ApplyLooks.
                UnitAppearanceCatalog catalog = loader.BuildPeople(people, TickRate.Default, looks);
                views._loader = loader;
                views._manifest = people;
                views._designsShown = looks ?? MatchTribeLooks.Classic;
                views._context = new PersonViewContext(catalog, shader, TerrainScale.Original);
                views._pool = new ViewPool<PersonView>(new PersonViewFactory(views._context), 0, log, "people");
                views.Registry.SetPool(EntityKind.Unit, views._pool);
                if (loader.MissingFiles.Count > 0)
                {
                    views.Problem = loader.MissingFiles.Count + " sheets missing (placeholders shown)";
                }
            }
            catch (FileNotFoundException e)
            {
                views.Problem = "no people manifest (" + Path.GetFileName(e.FileName) + "): Populous > Import > People, then Bake content";
            }
            catch (ContentFormatException e)
            {
                views.Problem = "malformed appearance manifest: " + e.Message;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                // Unreadable files or a manifest the catalogs refuse: the viewer keeps running without people.
                views.Problem = "appearance not loaded: " + e.Message;
            }

            if (views.Problem.Length > 0 && log != null && log.IsEnabled(LogLevel.Warning))
            {
                log.Write(LogLevel.Warning, "views", "[People] " + views.Problem);
            }

            return views;
        }

        /// <summary>
        /// A match's looks (plan F19.4.5): the tribes' names and UI colours from <paramref name="palette"/> (null keeps them) and
        /// each owner's shaman design from <paramref name="looks"/> (null: the classic designs). Call before <see cref="Bind"/>.
        /// </summary>
        public void ApplyLooks(MatchTribeLooks looks, TribePalette palette)
        {
            if (palette != null && Tribes != null && _loader != null)
            {
                Tribes.CopyFrom(_loader.BuildTribes(palette));
            }

            looks = looks ?? MatchTribeLooks.Classic;
            if (_context == null || _loader == null || SameDesigns(looks, _designsShown))
            {
                return;
            }

            _loader.ApplyShamanDesigns(_context.Catalog, _manifest, TickRate.Default, looks);
            _designsShown = looks;
        }

        private static bool SameDesigns(MatchTribeLooks a, MatchTribeLooks b)
        {
            for (int i = 0; i < TribeId.MaxTribes; i++)
            {
                TribeId tribe = TribeId.FromIndex(i);
                if (a.Get(tribe).ShamanDesign != b.Get(tribe).ShamanDesign)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Shows the units of a match (every view comes back from the previous one first).</summary>
        public void Bind(Match match)
        {
            Registry.Unbind();
            _world = match?.View;
            if (match == null)
            {
                return;
            }

            // The registry also holds the model pools (ModelViews), so it is bound even when people are not drawn.
            _context?.BindDefinitions(match.Definitions);
            Registry.Bind(match.View);
            _createdAtBind = _pool?.Created ?? 0;
        }

        /// <summary>Hides every view.</summary>
        public void Unbind() => Registry.Unbind();

        /// <summary>False hides every person (to measure the frame without them).</summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                if (_context != null)
                {
                    _context.Drawing = value;
                }
            }
        }

        /// <summary>How people keep their size on screen (default: as the original).</summary>
        public PersonSizing Sizing { get; set; } = PersonSizing.Original;

        /// <summary>The tribe whose eyes draw the people (the local player; <see cref="PersonViewContext.Viewer"/>).</summary>
        public Populous.Core.Identity.TribeId Viewer
        {
            set
            {
                if (_context != null)
                {
                    _context.Viewer = value;
                }
            }
        }

        /// <summary>
        /// Places every view; call after the camera moved. <paramref name="focusDepth"/> is the distance from the eye to
        /// the view's focus (the eye distance of the view), used by <see cref="PersonSizing.Original"/>.
        /// </summary>
        public void Refresh(float alpha, in CameraFrame camera, float focusDepth)
        {
            _yawSteps = camera.YawSteps;
            _alpha = alpha;
            if (!Visible)
            {
                return;
            }

            if (_context != null)
            {
                _context.Sizing = Sizing;
                _context.FocusDepth = focusDepth;
            }

            PersonSizingShader.Apply(Sizing, focusDepth);
            if (_context == null)
            {
                Registry.RefreshKind(EntityKind.Unit, alpha, camera);
                return;
            }

            _context.Sets.Fill(_world);
            if (UseJobs && _world != null)
            {
                // Every person at once with Burst (plan F18.1 P6); the same result as refreshing each view.
                _jobs.Draw(_world, Registry, _context, alpha, camera);
                return;
            }

            _context.Batch.Begin();
            Registry.RefreshKind(EntityKind.Unit, alpha, camera);
            using (BatchMarker.Auto())
            {
                _context.Batch.Draw();
            }
        }

        private static readonly Unity.Profiling.ProfilerMarker BatchMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.People.Batch");

        /// <summary>True (the default) draws the people with Burst jobs; false refreshes each view (the reference, to compare).</summary>
        public bool UseJobs { get; set; } = true;

        /// <summary>People drawn and draw calls of the last <see cref="Refresh"/> (the overlay).</summary>
        public int DrawnLastFrame => _context != null ? _context.Batch.LastDrawn : 0;

        /// <summary>Draw calls of the people's batch in the last <see cref="Refresh"/>.</summary>
        public int DrawCallsLastFrame => _context != null ? _context.Batch.LastDrawCalls : 0;

        /// <summary>World size of one sprite pixel (0 when people are not drawn); the scenery sprites use it too.</summary>
        public float UnitsPerPixel => _context != null ? _context.UnitsPerPixel : 0f;

        /// <summary>One line for the viewer's panel.</summary>
        public string StatusLine()
        {
            if (_context == null)
            {
                return "People: not drawn (" + Problem + ")";
            }

            return "Views: people " + Registry.ActiveViewsOf(EntityKind.Unit) + ", drawn " + DrawnLastFrame + " in " + DrawCallsLastFrame
                + " calls, made after load " + (_pool.Created - _createdAtBind) + (Problem.Length > 0 ? "\n" + Problem : string.Empty);
        }

        /// <summary>
        /// The sprite <paramref name="unit"/> shows in the world now (<see cref="PersonFrame.CellOf"/>, with the last refresh's camera
        /// turn and slide) and its recolour, wherever it stands; no sprite when it is gone, dying or has none (the side panel's shaman
        /// portrait).
        /// </summary>
        public Populous.UI.Hud.Ports.PortraitFrame Portrait(EntityId unit)
        {
            if (_context == null || _world == null || !_context.Tables.IsBuilt || !_world.Entities.Units.TryRead(unit, out int slot))
            {
                return default;
            }

            ref readonly Populous.Simulation.Entities.UnitData data = ref _world.Entities.Units.Read(slot);
            if (data.Life == Populous.Simulation.Units.UnitLife.Dying)
            {
                return default;
            }

            int cell = PersonFrame.CellOf(in data, unit.Raw, _world.Tick, _yawSteps, _alpha, _context.Viewer, in _context.Tables.Tables);
            Sprite sprite = cell >= 0 && cell < _context.Tables.Tables.Cells.Length && _context.Tables.Tables.Cells[cell].Group >= 0
                ? _context.Tables.SpriteOf(cell)
                : null;
            if (sprite == null)
            {
                return default;
            }

            // Recoloured like the world draws her (the sheets hold one set of colours plus a shade mask, plan F19.4.4).
            return new Populous.UI.Hud.Ports.PortraitFrame(sprite, _context.Catalog.MaskOf(sprite.texture),
                PersonFrame.ColourTribe(in data, _world.Tick, in _context.Tables.Tables));
        }

        /// <summary>Releases the people's batch.</summary>
        public void Dispose()
        {
            _context?.Dispose();
            _context = null;
            _jobs.Dispose();
            Registry.Unbind();
        }
    }
}
