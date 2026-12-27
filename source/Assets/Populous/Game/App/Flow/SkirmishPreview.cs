using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Populous.App.Content;
using Populous.App.Original;
using Populous.Data.Generation;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Skirmish;
using Populous.Presentation.Preview;
using Populous.Presentation.Terrain;
using Populous.Presentation.Worlds;
using Populous.Simulation.Terrain;
using Populous.UI.Menus;
using UnityEngine;

namespace Populous.App.Flow
{
    /// <summary>
    /// The skirmish screen's map picture (plan F19.5.5): the draft's map (a level, or the procedural map its spec makes)
    /// drawn by <see cref="MapPreviewRenderer"/> with its world's tables, and a marker on each start site, numbered and
    /// coloured by the seat on it. A changed map is drawn after <see cref="Settle"/> s without edits (a slider dragged
    /// across a procedural value makes one map, not one per step); while playing, a procedural map is generated off the main
    /// thread (the menu never stalls) and the newest edit waits for it. A press on a marker gives that site to the selected seat.
    /// </summary>
    public sealed class SkirmishPreview : Populous.UI.Menus.Screens.ISkirmishMapPreview, IDisposable
    {
        /// <summary>Seconds without a change before a new map is drawn.</summary>
        public const float Settle = 0.08f;

        /// <summary>Picture side, px.</summary>
        public const int Side = 256;

        private readonly Func<SkirmishDraft> _draft;
        private readonly Func<int, uint> _seatColour;
        private readonly Action<int> _press;
        private readonly Func<GameDefinitions> _definitions;
        private readonly Func<int> _edits;
        private readonly Dictionary<string, (WorldTables Tables, Color32[] Palette)> _worlds = new Dictionary<string, (WorldTables, Color32[])>(StringComparer.Ordinal);
        private readonly List<Vector2> _sites = new List<Vector2>();
        private readonly List<Vector2> _heads = new List<Vector2>();
        private readonly List<Vector2> _dots = new List<Vector2>();
        private readonly List<byte> _dotKinds = new List<byte>();

        // Dot colours and sides by kind (tree, worship site, wild person), as the mock-up's preview.
        private static readonly Color32[] DotColours = { new Color32(0x2e, 0x96, 0x28, 255), new Color32(0xf0, 0xc3, 0x5a, 255), new Color32(0xe8, 0xd8, 0xb0, 255) };
        private static readonly float[] DotSides = { 2f, 4f, 2f };
        private static readonly Color32 HeadMarker = new Color32(0x9a, 0x8c, 0x74, 255);
        private MapPreviewRenderer _renderer;
        private Texture2D _texture;
        private WorldCatalog _catalog;
        private bool _catalogRead;
        private SkirmishMapSource _drawn;
        private string _drawnSeats;
        private float _wait = -1f;
        private int _pictures;
        private int _markers;
        private string _lastMarkers;
        private int _seenEdits = int.MinValue;
        private SkirmishSetup _pending;
        private MapTypeCatalog _types;
        private Task<GeneratedMap> _job;
        private SkirmishSetup _jobSetup;
        private System.Diagnostics.Stopwatch _jobWatch;

        /// <summary>
        /// A preview of <paramref name="draft"/>'s map; <paramref name="press"/> gets a pressed site. <paramref name="edits"/> counts
        /// the draft's changes: the preview looks at the draft only when it moves (no work, no garbage on a quiet frame).
        /// </summary>
        public SkirmishPreview(Func<SkirmishDraft> draft, Func<int, uint> seatColour, Action<int> press, Func<GameDefinitions> definitions, Func<int> edits)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _draft = draft ?? throw new ArgumentNullException(nameof(draft));
            _seatColour = seatColour ?? throw new ArgumentNullException(nameof(seatColour));
            _press = press ?? throw new ArgumentNullException(nameof(press));
            _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        }

        /// <inheritdoc/>
        public Texture Texture => _texture;

        /// <inheritdoc/>
        public int Version => unchecked((_pictures * 7919) + _markers);

        /// <summary>The level drawn last, or null.</summary>
        public LevelDefinition Level { get; private set; }

        /// <inheritdoc />
        public bool ShapeChanged { get; private set; }

        /// <summary>The last draw's time, ms (a procedural map includes its generation).</summary>
        public long LastMs { get; private set; }

        /// <inheritdoc/>
        public int MarkerCount => _sites.Count + HeadMarkers;

        /// <inheritdoc/>
        public int SiteCount => _sites.Count;

        /// <inheritdoc/>
        public IReadOnlyList<HeadReward> AutoHeads { get; private set; } = Array.Empty<HeadReward>();

        // Numbered head markers after the sites, only while the heads are Custom (a press edits that head, plan F19.6 §9.2).
        private int HeadMarkers => _draft() is SkirmishDraft d && d.IsProcedural && d.Procedural.Heads?.Mode == HeadMode.Custom ? _heads.Count : 0;

        /// <inheritdoc/>
        public Vector2 MarkerAt(int i) => i < _sites.Count ? _sites[i] : _heads[i - _sites.Count];

        /// <inheritdoc/>
        public Color32 MarkerColour(int i)
        {
            if (i >= _sites.Count)
            {
                return HeadMarker;
            }

            int seat = SeatOn(i);
            uint rgb = seat > 0 ? _seatColour(seat) : 0x7a6a50u;
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        /// <inheritdoc/>
        public string MarkerText(int i)
        {
            if (i >= _sites.Count)
            {
                return "H" + (i - _sites.Count + 1).ToString(CultureInfo.InvariantCulture);
            }

            int seat = SeatOn(i);
            return seat > 0 ? seat.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        /// <inheritdoc/>
        public void Press(int i) => _press(i);

        /// <inheritdoc/>
        public int DotCount => _dots.Count;

        /// <inheritdoc/>
        public Vector2 DotAt(int i) => _dots[i];

        /// <inheritdoc/>
        public Color32 DotColour(int i) => DotColours[_dotKinds[i]];

        /// <inheritdoc/>
        public float DotSize(int i) => DotSides[_dotKinds[i]];

        /// <summary>The dot kind of a placement: 0 tree, 1 worship site (stone head, obelisk, totem, vault), 2 wild person; else none.</summary>
        public static int DotKind(LevelPlacement p)
        {
            string id = p.DefinitionId;
            if (p.Kind == Populous.Core.Identity.EntityKind.Scenery && id.StartsWith("tree-", StringComparison.Ordinal))
            {
                return 0;
            }

            if (id == "stone-head" || id == "obelisk" || id == "totem-pole" || id == "vault-of-knowledge")
            {
                return 1;
            }

            return p.Kind == Populous.Core.Identity.EntityKind.Unit && id == "wild" ? 2 : -1;
        }

        /// <inheritdoc/>
        public void Tick(float seconds)
        {
            SkirmishDraft draft = _draft();
            if (draft == null)
            {
                return;
            }

            int edits = _edits();
            if (edits != _seenEdits)
            {
                _seenEdits = edits;
                Changed(draft);
            }

            if (_job != null && _job.IsCompleted)
            {
                Finish();
            }

            if (_pending != null)
            {
                _wait -= seconds;
                if (_wait <= 0f && _job == null)
                {
                    SkirmishSetup setup = _pending;
                    _pending = null;
                    _wait = -1f;
                    if (!(Application.isPlaying && _drawn != null && setup.Map.IsProcedural && Start(setup)))
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        Show(setup, Load(setup), watch);
                    }
                }
            }
        }

        // Starts generating setup's map off the main thread (content read here); false when its spec cannot be made.
        private bool Start(SkirmishSetup setup)
        {
            ProceduralMapSpec spec;
            MapTypeCatalog types;
            List<HeadSpell> pool;
            try
            {
                spec = SkirmishLevelBuilder.ProceduralSpec(setup, _definitions());
                types = Types();
                pool = HeadSpell.Pool(_definitions().Spells);
            }
            catch (Exception e) when (IsContentError(e))
            {
                return false; // the synchronous path logs it
            }

            _jobSetup = setup;
            _jobWatch = System.Diagnostics.Stopwatch.StartNew();
            _job = Task.Run(() => ProceduralMapGenerator.Generate(spec, types, pool));
            return true;
        }

        // The finished job's map drawn (or none when it failed).
        private void Finish()
        {
            Task<GeneratedMap> job = _job;
            _job = null;
            LevelDefinition level = null;
            if (job.Status == TaskStatus.RanToCompletion)
            {
                level = job.Result.Level;
                ShapeChanged = job.Result.Report.ShapeChanged;
                AutoHeads = job.Result.AutoHeads;
            }
            else
            {
                Debug.LogWarning("[Skirmish] no preview (" + job.Exception?.GetBaseException().Message + ").");
            }

            Show(_jobSetup, level, _jobWatch);
            _jobSetup = null;
        }

        // setup's map (a procedural one generated here), or null with a warning.
        private LevelDefinition Load(SkirmishSetup setup)
        {
            try
            {
                if (!setup.Map.IsProcedural)
                {
                    ShapeChanged = false;
                    AutoHeads = Array.Empty<HeadReward>();
                    return BakedContentReader.ReadLevel(setup.Map.LevelId);
                }

                GeneratedMap map = ProceduralMapGenerator.Generate(SkirmishLevelBuilder.ProceduralSpec(setup, _definitions()), Types(), HeadSpell.Pool(_definitions().Spells));
                ShapeChanged = map.Report.ShapeChanged;
                AutoHeads = map.AutoHeads;
                return map.Level;
            }
            catch (Exception e) when (IsContentError(e))
            {
                Debug.LogWarning("[Skirmish] no preview (" + e.Message + ").");
                return null;
            }
        }

        private static bool IsContentError(Exception e) =>
            e is ArgumentException || e is InvalidOperationException || e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException;

        // The map types, read once (the generator remembers its choices per catalog).
        private MapTypeCatalog Types() => _types ?? (_types = BakedContentReader.ReadMapTypes());

        // Draws level (setup's map) or, with none, clears the picture's sites and dots.
        private void Show(SkirmishSetup setup, LevelDefinition level, System.Diagnostics.Stopwatch watch)
        {
            if (level != null)
            {
                Draw(level);
                LastMs = watch.ElapsedMilliseconds;
                _drawn = setup.Map;
                _drawnSeats = ShapeSeats(setup);
            }
            else
            {
                // No picture for this map: no stale sites either (a press would give a site of the last map).
                _drawn = null;
                Level = null;
                _sites.Clear();
                _heads.Clear();
                AutoHeads = Array.Empty<HeadReward>();
                _dots.Clear();
                _dotKinds.Clear();
                _markers++;
            }
        }

        // The draft moved: a new map waits until the edits settle (each edit restarts the wait; a level shows at once).
        private void Changed(SkirmishDraft draft)
        {
            string markers = MarkerKey(draft);
            if (markers != _lastMarkers)
            {
                _lastMarkers = markers;
                _markers++;
            }

            SkirmishSetup setup;
            try
            {
                setup = draft.Build();
            }
            catch (ArgumentException)
            {
                return; // an unfinished edit: keep the last picture
            }

            // Against the map on its way when one is being generated (else the drawn one).
            SkirmishMapSource shown = _job != null ? _jobSetup.Map : _drawn;
            string shownSeats = _job != null ? ShapeSeats(_jobSetup) : _drawnSeats;
            if (shown == null || !shown.Equals(setup.Map) || (setup.Map.IsProcedural && ShapeSeats(setup) != shownSeats))
            {
                _pending = setup;
                _wait = setup.Map.IsProcedural && _drawn != null ? Settle : 0f;
            }
            else
            {
                _pending = null; // back to the map on show
                _wait = -1f;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_texture != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_texture);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_texture); // tests and the editor
                }

                _texture = null;
            }
        }

        // Draws level and takes its sites and dots.
        private void Draw(LevelDefinition level)
        {
            MapGrid grid = MapGridFactory.Create(level);
            if (_renderer == null)
            {
                _renderer = new MapPreviewRenderer(Side);
                _texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false, false)
                {
                    name = "Skirmish preview", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
            }

            (WorldTables tables, Color32[] palette) = World(level.World);
            _renderer.Render(grid, tables, palette);
            _texture.SetPixels32(_renderer.Pixels);
            _texture.Apply(false, false);
            Level = level;
            _sites.Clear();
            int units = grid.Metrics.WorldUnits;
            foreach (LevelTribe tribe in level.Tribes)
            {
                _sites.Add(new Vector2((tribe.StartPosition.UnitsX + 0.5f) / units, (tribe.StartPosition.UnitsZ + 0.5f) / units));
            }

            _heads.Clear();
            foreach (LevelTrigger trigger in level.Triggers)
            {
                if (trigger.Site >= 0 && trigger.Site < level.Placements.Count
                    && level.Placements[trigger.Site].DefinitionId == StoneHeadStage.HeadId)
                {
                    _heads.Add(new Vector2((trigger.Position.UnitsX + 0.5f) / units, (trigger.Position.UnitsZ + 0.5f) / units));
                }
            }

            _dots.Clear();
            _dotKinds.Clear();
            for (int kind = 0; kind < DotColours.Length; kind++)
            {
                // Trees first, then the rest over them.
                foreach (LevelPlacement p in level.Placements)
                {
                    if (DotKind(p) == kind)
                    {
                        _dots.Add(new Vector2((p.Position.UnitsX + 0.5f) / units, (p.Position.UnitsZ + 0.5f) / units));
                        _dotKinds.Add((byte)kind);
                    }
                }
            }

            _pictures++;
        }

        // The world's tables and palette (read once per world), or none (the plain ramp).
        private (WorldTables, Color32[]) World(string id)
        {
            if (id == null)
            {
                return (null, null);
            }

            if (_worlds.TryGetValue(id, out var cached))
            {
                return cached;
            }

            if (!_catalogRead)
            {
                _catalogRead = true;
                _catalog = GameAssets.Current.Worlds(null);
            }

            (WorldTables, Color32[]) entry = (null, null);
            if (_catalog != null && _catalog.TryGet(id, out WorldAsset world) && world != null)
            {
                try
                {
                    entry = (WorldTables.From(world), MapPreviewRenderer.ReadPalette(world.Palette));
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning("[Skirmish] world " + id + " has no tables (" + e.Message + "): plain preview.");
                }
            }

            _worlds[id] = entry;
            return entry;
        }

        private int SeatOn(int site)
        {
            SkirmishDraft draft = _draft();
            if (draft == null)
            {
                return 0;
            }

            for (int seat = 1; seat <= draft.Sites; seat++)
            {
                SkirmishSeat.Builder b = draft.Seat(seat);
                if (b.Control != SeatControl.Closed && b.Site == site)
                {
                    return seat;
                }
            }

            return 0;
        }

        // What of the seats shapes a procedural map: teams and terrain advantage by site.
        private string ShapeSeats(SkirmishSetup setup)
        {
            if (!setup.Map.IsProcedural)
            {
                return string.Empty;
            }

            var text = new System.Text.StringBuilder();
            foreach (SkirmishSeat seat in setup.Seats)
            {
                text.Append(seat.Site).Append(':').Append(seat.Team).Append(':').Append(seat.TerrainAdvantage).Append(';');
            }

            // The start plateau grows with the start buildings (plan F19.6 §9.3).
            text.Append('r').Append(SkirmishLevelBuilder.StartRadius(setup, _definitions()));
            return text.ToString();
        }

        // What the markers show: each open seat's site and colour.
        private string MarkerKey(SkirmishDraft draft)
        {
            var text = new System.Text.StringBuilder();
            for (int seat = 1; seat <= draft.Sites; seat++)
            {
                SkirmishSeat.Builder b = draft.Seat(seat);
                text.Append((int)b.Control).Append(':').Append(b.Site).Append(':').Append(_seatColour(seat)).Append(';');
            }

            text.Append(draft.Procedural?.Heads?.Mode == HeadMode.Custom ? 'H' : '-');

            return text.ToString();
        }
    }
}
