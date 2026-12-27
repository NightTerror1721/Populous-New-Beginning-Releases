using System;
using System.Collections.Generic;
using System.IO;
using Populous.App.Content;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Presentation.Appearance;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Matches;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's scenery and buildings (plan F5.8, F5.9): reads <c>models.json</c> through <see cref="ContentFile"/>,
    /// builds the catalog from the built-in asset table, and keeps one pooled <see cref="ModelView"/> per scenery item and
    /// building of the match on screen, in the registry the people use.
    /// </summary>
    public sealed class ModelViews : IDisposable
    {
        private readonly EntityViewRegistry _registry;
        private readonly Transform _root;
        private static readonly int FlameFrameId = Shader.PropertyToID("_ModelFlameFrame");
        private static readonly int FlameFramesId = Shader.PropertyToID("_ModelFlameFrames");

        private ModelViewContext _context;
        private RememberedModels _remembered;
        private Mesh _placeholder;
        private Match _match;
        private int _ticksPerTurn = 1;
        private int _flameFrames;

        private ModelViews(EntityViewRegistry registry, Transform root)
        {
            _registry = registry;
            _root = root;
        }

        /// <summary>False when the models manifest or the asset table is missing (nothing is drawn).</summary>
        public bool IsAvailable => _context != null;

        /// <summary>Why models are not drawn, or empty.</summary>
        public string Problem { get; private set; } = string.Empty;

        /// <summary>The shared state of the views (tools and the viewer's options).</summary>
        public ModelViewContext Context => _context;

        /// <summary>Loads the manifest and registers the scenery and building pools. Never throws for missing content.</summary>
        /// <remarks>
        /// <paramref name="spriteShader"/> (<c>Populous/EntitySprite</c>) draws the scenery that the original draws as
        /// sprites, at the people's <paramref name="unitsPerPixel"/> (0 = a default); null shows them as the placeholder.
        /// </remarks>
        public static ModelViews Create(IAppearanceAssetSource assets, Shader shader, TribeAppearanceSet tribes, EntityViewRegistry registry,
            ILog log, Transform root, Shader spriteShader = null, float unitsPerPixel = 0f)
        {
            var views = new ModelViews(registry ?? throw new ArgumentNullException(nameof(registry)), root);
            if (assets == null)
            {
                views.Problem = "no appearance asset table (Populous > Import > Models)";
                return views;
            }

            if (shader == null)
            {
                views.Problem = "shader Populous/EntityModel not found";
                return views;
            }

            try
            {
                ModelsAppearance manifest = BakedContentReader.ReadModelsAppearance();
                views._placeholder = PlaceholderModel.BuildCube();
                ModelAppearanceCatalog catalog = new AppearanceLoader(assets, log).BuildModels(manifest, views._placeholder);
                views._context = new ModelViewContext(catalog, shader, TerrainScale.Original, tribes, spriteShader, unitsPerPixel);
                views._flameFrames = manifest.FlameFrames;
                registry.SetPool(EntityKind.Scenery, new ViewPool<ModelView>(new ModelViewFactory(views._context, EntityKind.Scenery, root), 0, log, "scenery"));
                registry.SetPool(EntityKind.Building, new ViewPool<ModelView>(new ModelViewFactory(views._context, EntityKind.Building, root), 0, log, "buildings"));
                views._remembered = new RememberedModels( // their own pools, made as needed: few things are gone unseen
                    new ViewPool<ModelView>(new ModelViewFactory(views._context, EntityKind.Building, root), 0),
                    new ViewPool<ModelView>(new ModelViewFactory(views._context, EntityKind.Scenery, root), 0));
                registry.SetPool(EntityKind.Vehicle, new ViewPool<ModelView>(new ModelViewFactory(views._context, EntityKind.Vehicle, root), 0, log, "vehicles"));
            }
            catch (FileNotFoundException e)
            {
                views.Problem = "no models manifest (" + Path.GetFileName(e.FileName) + "): Populous > Import > Models, then Bake content";
            }
            catch (ContentFormatException e)
            {
                views.Problem = "malformed models manifest: " + e.Message;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                views.Problem = "models not loaded: " + e.Message;
            }

            if (views.Problem.Length > 0 && log != null && log.IsEnabled(LogLevel.Warning))
            {
                log.Write(LogLevel.Warning, "views", "[Models] " + views.Problem);
            }

            return views;
        }

        /// <summary>Uses the level's model set and world (call before the registry is bound to the match).</summary>
        public void Bind(Match match)
        {
            if (_context == null || match == null)
            {
                return;
            }

            _context.BindDefinitions(match.Definitions, match.Setup.Level.ModelSet);
            _context.SetWorld(match.Setup.Level.World);
            _match = match;
            _remembered?.Clear();
            _ticksPerTurn = new TickConverter(TimeBase.Original, match.View.Rate).DurationToTicks(1);
        }

        /// <summary>False hides every model.</summary>
        public bool Visible
        {
            get => _root == null || _root.gameObject.activeSelf;
            set
            {
                if (_root != null)
                {
                    _root.gameObject.SetActive(value);
                }
            }
        }

        /// <summary>
        /// Places every scenery and building view; call after the camera moved. <paramref name="sizing"/> and
        /// <paramref name="focusDepth"/> are the people's: the sprite scenery keeps its size on screen the same way.
        /// </summary>
        public void Refresh(float alpha, in CameraFrame camera, PersonSizing sizing, float focusDepth)
        {
            if (_context == null || !Visible)
            {
                return;
            }

            _context.Sizing = sizing;
            _context.FocusDepth = focusDepth;
            PersonSizingShader.Apply(sizing, focusDepth);

            // The flames move one frame a game turn, every building in step (the original's tile 92 table); a fire scenery
            // adds its own phase to it (ModelView, plan F6.9).
            long turn = _match != null ? _match.View.Tick / _ticksPerTurn : 0;
            Shader.SetGlobalFloat(FlameFrameId, _flameFrames > 0 ? (float)(turn % _flameFrames) : 0f);
            Shader.SetGlobalFloat(FlameFramesId, _flameFrames);

            _context.Dust.BeginFrame();
            _context.Splashes.BeginFrame();
            _registry.RefreshKind(EntityKind.Scenery, alpha, camera);
            _registry.RefreshKind(EntityKind.Building, alpha, camera);
            _registry.RefreshKind(EntityKind.Vehicle, alpha, camera);
            _remembered.Refresh(_match?.View, _context.Sight, alpha, camera); // F13.12: gone since they were seen
        }

        /// <summary>
        /// Starts the blasts' jolts: every building, and every tree or fire scenery (in the original: models 1–6 and 10), whose
        /// cell is in a jolt's rings 0 … n (⌊√(dx² + dz²)⌋ ≤ n) of the blast cell. [P] A building counts by its anchor cell
        /// (the original also takes the cells its footprint covers).
        /// </summary>
        public void ApplyJolts(IReadOnlyList<Populous.Presentation.Effects.BlastJolt> jolts)
        {
            if (_context == null || _match == null || jolts == null || jolts.Count == 0)
            {
                return;
            }

            IWorldView world = _match.View;
            MapMetrics metrics = world.Map.Metrics;
            foreach (Populous.Presentation.Effects.BlastJolt jolt in jolts)
            {
                CellCoord centreCell = metrics.CellOf(jolt.Centre);
                WorldCoord centre = metrics.CellCenter(centreCell);
                int limit = (jolt.Rings + 1) * (jolt.Rings + 1);
                foreach (EntityKind kind in JoltedKinds)
                {
                    for (int i = 0; i < _registry.ActiveViewsOf(kind); i++)
                    {
                        if (!(_registry.ActiveView(kind, i) is ModelView view) || !Jolted(world, kind, view))
                        {
                            continue;
                        }

                        WorldOffset delta = metrics.Offset(view.Place, centre);
                        CellCoord cell = metrics.CellOf(view.Place);
                        int dx = metrics.Offset(metrics.CellCenter(cell), centre).RawX >> (WorldCoord.SubUnitBits + MapMetrics.UnitsPerCellShift);
                        int dz = metrics.Offset(metrics.CellCenter(cell), centre).RawZ >> (WorldCoord.SubUnitBits + MapMetrics.UnitsPerCellShift);
                        if ((dx * dx) + (dz * dz) >= limit)
                        {
                            continue;
                        }

                        var offsetCells = new Vector2(delta.RawX / (float)(MapMetrics.UnitsPerCell << WorldCoord.SubUnitBits),
                            delta.RawZ / (float)(MapMetrics.UnitsPerCell << WorldCoord.SubUnitBits));
                        view.StartJolt(offsetCells, jolt.Strength, jolt.Reach);
                    }
                }
            }
        }

        private static readonly EntityKind[] JoltedKinds = { EntityKind.Building, EntityKind.Scenery };

        // Buildings of any owner; trees and fires among the scenery.
        private static bool Jolted(IWorldView world, EntityKind kind, ModelView view)
        {
            if (kind == EntityKind.Building)
            {
                return true;
            }

            var roles = world.Definitions.Scenery(view.ShownDefinition).Roles;
            return (roles & (Populous.Data.Definitions.SceneryRoles.Tree | Populous.Data.Definitions.SceneryRoles.Fire)) != 0;
        }

        /// <summary>One line for the viewer's panel.</summary>
        public string StatusLine()
        {
            if (_context == null)
            {
                return "Models: not drawn (" + Problem + ")";
            }

            int missing = _context.Catalog.Reported.Count;
            return "Views: scenery " + _registry.ActiveViewsOf(EntityKind.Scenery) + ", buildings " + _registry.ActiveViewsOf(EntityKind.Building)
                + (missing > 0 ? " (" + missing + " missing, see the log)" : string.Empty);
        }

        /// <summary>Destroys the materials and the placeholder.</summary>
        public void Dispose()
        {
            _context?.Dispose();
            _context = null;
            if (_placeholder != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_placeholder);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_placeholder);
                }

                _placeholder = null;
            }
        }
    }
}
