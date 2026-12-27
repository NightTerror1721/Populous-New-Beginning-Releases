using System;
using Populous.Core.Spatial;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using Populous.Simulation.Worship;
using Populous.UI.Hud;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner: the ground (<see cref="ScannerImage"/>, rebuilt by the terrain's changed regions), the dots of each world
    /// update (<see cref="ScannerDotSource"/> → <see cref="ScannerDotsJob"/> straight into the texture), scrolled and turned
    /// with the camera (<see cref="Hud.Ports.ICameraPort"/>), the overlay (circle, north arrow, fights blinking every 4 turns,
    /// frame). Left click: the camera jumps there; right click: <see cref="WorldView"/>. Without a camera port the map stays
    /// centred on cell (0, 0), unturned. 0 B per frame.
    /// </summary>
    public sealed class ScannerPresenter : IHudPresenter, IDisposable
    {
        /// <summary>Game turns a second of the original (the dots' redraw and the blink count turns).</summary>
        public const int OriginalTurnsPerSecond = 12;

        private static readonly ProfilerMarker TickMarker = new ProfilerMarker("Populous.Hud.Scanner");
        private readonly ScannerSettings _settings;
        private readonly ScannerView _view;
        private readonly ScannerImage _image;
        private readonly ScannerDotSource _dots;
        private NativeArray<Color32> _fills;
        private NativeArray<Color32> _outlines;
        private NativeArray<byte> _masks;
        private NativeArray<int> _sizes;
        private Texture2D _texture;
        private HudContext _context;
        private IWorldView _world;
        private ScannerColours _colours;
        private IScannerLook _look;
        private long _terrainCursor;
        private long _drawnTurn = long.MinValue;
        private bool _baseDirty;
        private CellCoord _drawnCentre = new CellCoord(int.MinValue, 0);
        private int _drawnAngle = int.MinValue;
        private bool _drawnBlink;
        private bool _overlayDirty;
        private bool _visible;
        private bool _hasGargoyle; // the victory gargoyle's site, looked for at the bind (it never moves)
        private WorldCoord _gargoyle;

        /// <summary>Builds the scanner at the <c>scanner</c> block of <paramref name="layout"/> (the panel's top block when absent).</summary>
        public ScannerPresenter(RectTransform layer, RectTransform inputLayer, HudLayout layout, ScannerSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            RectInt rect = new RectInt(0, 0, 100, 96);
            int bottom = rect.height;
            if (layout != null)
            {
                foreach (HudBlockLayout b in layout.Blocks)
                {
                    if (b.Kind == "scanner")
                    {
                        rect = new RectInt(b.X, b.Y, b.Width, b.Height);
                    }
                }

                bottom = Math.Min(rect.y + rect.height, layout.TabY);
            }

            _view = new ScannerView(layer, inputLayer, rect, bottom);
            _image = new ScannerImage(settings.TextureSide);
            _dots = new ScannerDotSource(settings);
            BuildStamps();
            float quad = rect.width * settings.ZoomPermille / 1000f;
            _view.SetMap(null, quad, settings.MaskRadius);
        }

        /// <summary>The scanner's map texture (ground + dots; the World View's globe shows it too). Null before the first bind.</summary>
        public Texture2D Texture => _texture;

        /// <summary>The world's colours for the ground (null: a plain height ramp). Setting it rebuilds the ground.</summary>
        public IScannerLook Look
        {
            get => _look;
            set
            {
                _look = value;
                _baseDirty = true;
                if (_context != null)
                {
                    BindColours();
                }
            }
        }

        /// <summary>
        /// The land as the viewer knows it (F13.12: its grey fog), or null: the match's. Its owner tells the regions that changed
        /// (<see cref="RefreshLand"/>); the match's own changes are then not drawn. Setting it rebuilds the ground.
        /// </summary>
        public MapGrid Land
        {
            get => _land;
            set
            {
                _baseDirty |= !ReferenceEquals(_land, value);
                _land = value;
            }
        }

        private MapGrid _land;

        /// <summary><see cref="Land"/> changed in <paramref name="region"/>.</summary>
        public void RefreshLand(CellRegion region)
        {
            if (_land != null && !_baseDirty)
            {
                _image.Rebuild(_land, _look, region);
                _drawnTurn = long.MinValue;
            }
        }

        /// <summary>The tribes' own colours (<c>tribes.json</c>), used when the world has no palette.</summary>
        public Color32[] TribeColours { get; set; } = Array.Empty<Color32>();

        /// <summary>
        /// The HUD messages: alerts with a place (kinds kept on zoom) ping on the map, growing rings in the Modern theme, a
        /// blinking dot in the Classic one (plan F13.5 / F13.7). Null: none.
        /// </summary>
        public Populous.Simulation.Messages.MessageQueue Alerts { get; set; }

        /// <summary>When the alerts came: a new one sends one stronger ring, twice as wide (E7). Null: none.</summary>
        public Populous.Simulation.Messages.MessageArrivals Arrivals { get; set; }

        /// <summary>Seconds a ping ring takes to grow.</summary>
        public const float PingSeconds = 1.2f;

        /// <summary>Largest ping ring, virtual px.</summary>
        public const float PingRadius = 9f;

        /// <summary>Called on a right click (the World View, F13.5).</summary>
        public Action WorldView { get; set; }

        /// <summary>The view (tests).</summary>
        public ScannerView View => _view;

        /// <summary>The dot source (tests, bench).</summary>
        public ScannerDotSource Dots => _dots;

        /// <summary>Time the last tick took, ms (bench).</summary>
        public double LastTickMs { get; private set; }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _world = context?.World?.View;
            _dots.Bind(_world, context?.World != null ? context.World.LocalTribe : default);
            _view.Overlay.Source = context?.Atlas;
            _hasGargoyle = TryGargoyle(_world, out _gargoyle);
            _overlayDirty = true;
            _terrainCursor = -1; // the first read asks for the whole map
            _baseDirty = true;
            _drawnTurn = long.MinValue;
            _drawnAngle = int.MinValue;
            if (_texture == null)
            {
                int side = _settings.TextureSide;
                _texture = new Texture2D(side, side, TextureFormat.RGBA32, false, false)
                {
                    name = "Scanner",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.DontSave,
                };
            }

            _view.SetMap(_texture, _view.QuadSide, _settings.MaskRadius);
            if (context != null)
            {
                BindColours();
            }
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            using (TickMarker.Auto())
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                Update(realTime);
                LastTickMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            }
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _world = null;
            _dots.Bind(null, default);
            SetVisible(false);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Unbind();
            _view.Dispose();
            _image.Dispose();
            _dots.Dispose();
            Free(ref _fills);
            Free(ref _outlines);
            Free(ref _masks);
            Free(ref _sizes);
            if (_texture != null)
            {
                UnityEngine.Object.Destroy(_texture);
                _texture = null;
            }
        }

        /// <summary>
        /// The cell under <paramref name="offset"/> (virtual px from the widget's centre, y up) for the camera at <paramref name="centre"/>
        /// turned <paramref name="angle"/> steps, the map quad <paramref name="quadSide"/> wide.
        /// </summary>
        public static CellCoord CellUnder(Vector2 offset, CellCoord centre, int angle, float quadSide, in MapMetrics metrics)
        {
            float a = -angle * Mathf.PI * 2f / 2048f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            var unturned = new Vector2((offset.x * cos) - (offset.y * sin), (offset.x * sin) + (offset.y * cos));
            return ScannerImage.CellAt(centre, unturned / quadSide, metrics);
        }

        /// <summary>Where world point <paramref name="p"/> shows: virtual px from the widget's centre, y up.</summary>
        public static Vector2 OffsetOf(WorldCoord p, CellCoord centre, int angle, float quadSide, in MapMetrics metrics)
        {
            int cellRaw = metrics.WorldRawSize / metrics.CellsPerSide;
            long cx = ((long)centre.X * cellRaw) + (cellRaw / 2), cz = ((long)centre.Z * cellRaw) + (cellRaw / 2);
            float half = metrics.WorldRawSize * 0.5f;
            float dx = Wrap(p.RawX - cx, metrics.WorldRawSize, half), dz = Wrap(p.RawZ - cz, metrics.WorldRawSize, half);
            var v = new Vector2(dx / metrics.WorldRawSize * quadSide, dz / metrics.WorldRawSize * quadSide);
            float a = angle * Mathf.PI * 2f / 2048f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            return new Vector2((v.x * cos) - (v.y * sin), (v.x * sin) + (v.y * cos));
        }

        private static float Wrap(long d, int size, float half)
        {
            long m = ((d % size) + size) % size;
            return m >= half ? m - size : m;
        }

        private void Update(double realTime)
        {
            IHudWorld world = _context?.World;
            if (world == null || !world.HasMatch || _world == null || _texture == null)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);
            MapGrid grid = _land ?? _world.Map;
            while (world.TerrainChanges.Next(ref _terrainCursor, out CellRegion region, out bool whole))
            {
                if (whole)
                {
                    _baseDirty = true;
                }
                else if (!_baseDirty && _land == null)
                {
                    _image.Rebuild(grid, _look, region);
                    _drawnTurn = long.MinValue;
                }
            }

            if (_baseDirty)
            {
                _baseDirty = false;
                _image.RebuildAll(grid, _look);
                _drawnTurn = long.MinValue;
            }

            // Once per game turn of the original (12 a second; the original redraws the dots each turn): 4 ticks at 48 a
            // second.
            long tick = _world.Tick;
            long turn = tick * OriginalTurnsPerSecond / Math.Max(1, _world.Rate.TicksPerSecond);
            if (turn != _drawnTurn)
            {
                _drawnTurn = turn;
                DrawDots();
                _overlayDirty = true;
            }

            Hud.Ports.ICameraPort camera = _context.Camera;
            CellCoord centre = camera != null ? camera.Centre : default;
            int angle = camera != null ? camera.Angle & 2047 : 0;
            bool blink = (turn & _settings.BlinkMask) != 0;
            if (centre != _drawnCentre || angle != _drawnAngle)
            {
                _drawnCentre = centre;
                _drawnAngle = angle;
                _view.Place(ScannerImage.UvRect(centre, grid.Metrics.CellsPerSide), angle * 360f / 2048f);
                _view.Overlay.SetAngle(angle * Mathf.PI * 2f / 2048f);
                _overlayDirty = true;
            }

            if (_overlayDirty || blink != _drawnBlink)
            {
                _overlayDirty = false;
                _drawnBlink = blink;
                PlaceFights(blink, centre, angle, grid.Metrics);
                PlaceGargoyle(centre, angle, grid.Metrics);
                _pingsDirty = true;
            }

            PlacePings(realTime, blink, centre, angle, grid.Metrics);

            if (_view.Input.Take(out Vector2 offset, out bool secondary))
            {
                if (secondary)
                {
                    WorldView?.Invoke();
                }
                else
                {
                    camera?.JumpTo(CellUnder(offset, centre, angle, _view.QuadSide, grid.Metrics));
                    _context.Sounds.Play(Populous.Data.Audio.UiSound.ScannerClick);
                }
            }
        }

        private void DrawDots()
        {
            int side = _settings.TextureSide;
            _dots.Collect(side);
            var job = new ScannerDotsJob
            {
                Pixels = _texture.GetPixelData<Color32>(0),
                Dots = _dots.Dots,
                Base = _image.Base,
                Fills = _fills,
                Outlines = _outlines,
                Masks = _masks,
                Sizes = _sizes,
                Count = _dots.Count,
                Side = side,
            };
            job.Schedule().Complete();
            _texture.Apply(false, false);
        }

        private bool _pingsDirty;
        private bool _pulsed; // the last placing drew an arrival ring: draw once more when it ends
        private int _pingsVersion = -1;

        private void PlacePings(double realTime, bool blink, CellCoord centre, int angle, in MapMetrics metrics)
        {
            Populous.Simulation.Messages.MessageQueue queue = Alerts;
            bool classic = _context.Theme != null && _context.Theme.Id == "Classic";
            int version = queue != null ? queue.Version : -1;
            bool any = false;
            for (int i = 0; queue != null && i < queue.Count && !any; i++)
            {
                any = queue[i].HasLocation && (queue.Kinds[queue[i].Kind].Flags & Populous.Data.Ui.MessageFlags.ZoomKeeps) != 0;
            }

            // Rings move every frame; dots only on the blink, a move or a new list; an arrival pulse every frame it runs.
            bool pulsing = any && Arrivals != null && Arrivals.Any;
            if (!any && _pingsVersion == version && !_pingsDirty && !_pulsed)
            {
                return;
            }

            if (any && classic && !_pingsDirty && _pingsVersion == version && !pulsing && !_pulsed)
            {
                return;
            }

            _pulsed = pulsing;

            _pingsDirty = false;
            _pingsVersion = version;
            ScannerOverlayGraphic overlay = _view.Overlay;
            overlay.ClearPings();
            if (!any || (classic && !blink && !pulsing))
            {
                return;
            }

            float limit = _settings.MaskRadius * _settings.MaskRadius;
            float phase = (float)(realTime / PingSeconds % 1.0);
            Color32[] colours = TribeColours.Length > 0 ? TribeColours : Populous.UI.Messages.MessagePresenter.DefaultTribeColours;
            for (int i = 0; i < queue.Count; i++)
            {
                Populous.Simulation.Messages.Message m = queue[i];
                if (!m.HasLocation || (queue.Kinds[m.Kind].Flags & Populous.Data.Ui.MessageFlags.ZoomKeeps) == 0)
                {
                    continue;
                }

                Vector2 p = OffsetOf(m.Location, centre, angle, _view.QuadSide, metrics);
                if (p.sqrMagnitude > limit)
                {
                    continue;
                }

                int t = m.Tribe.IsNeutral ? -1 : m.Tribe.Index;
                Color32 colour = t >= 0 && t < colours.Length ? colours[t] : new Color32(255, 255, 255, 255);
                int arrival = pulsing ? Arrivals.Progress(m.Serial) : -1;
                if (arrival >= 0)
                {
                    overlay.AddPing(p, ArrivalRadius(arrival), Fade(colour, arrival), false);
                }

                if (classic && !blink)
                {
                    continue;
                }

                if (classic)
                {
                    overlay.AddPing(p, 1.5f, colour, true);
                    continue;
                }

                for (int k = 0; k < 2; k++)
                {
                    float f = (phase + (k * 0.5f)) % 1f;
                    Color32 c = colour;
                    c.a = (byte)Mathf.RoundToInt(255f * (1f - f));
                    overlay.AddPing(p, 1.5f + (f * (PingRadius - 1.5f)), c, false);
                }
            }
        }

        /// <summary>The arrival ring's radius at <paramref name="permille"/> of its run: from the dot out to twice a ping's.</summary>
        public static float ArrivalRadius(int permille) => 1.5f + (Mathf.Clamp(permille, 0, 1000) / 1000f * ((2f * PingRadius) - 1.5f));

        private static Color32 Fade(Color32 colour, int permille)
        {
            colour.a = (byte)Mathf.RoundToInt(255f * (1f - (Mathf.Clamp(permille, 0, 1000) / 1000f)));
            return colour;
        }

        // Plan F19.6 §9.4: the site whose worship wins the match, marked while it is inside the round map.
        private void PlaceGargoyle(CellCoord centre, int angle, in MapMetrics metrics)
        {
            Vector2 p = _hasGargoyle ? OffsetOf(_gargoyle, centre, angle, _view.QuadSide, metrics) : default;
            _view.Overlay.SetMark(_hasGargoyle && p.sqrMagnitude <= _settings.MaskRadius * _settings.MaskRadius, p);
        }

        private static bool TryGargoyle(IWorldView world, out WorldCoord at)
        {
            at = default;
            int trigger = WorshipSites.FindWinMatch(world);
            if (trigger < 0 || world.SiteBindings == null)
            {
                return false;
            }

            Populous.Core.Identity.EntityId site = world.SiteBindings.SiteOf(trigger);
            if (site.IsNone || !world.Entities.Scenery.TryRead(site, out int slot))
            {
                return false;
            }

            at = world.Entities.Scenery.Read(slot).Transform.Position;
            return true;
        }

        private void PlaceFights(bool blink, CellCoord centre, int angle, in MapMetrics metrics)
        {
            ScannerOverlayGraphic overlay = _view.Overlay;
            overlay.ClearFights();
            if (!blink)
            {
                return;
            }

            float limit = _settings.MaskRadius * _settings.MaskRadius;
            ReadOnlySpan<WorldCoord> fights = _dots.Fights;
            for (int i = 0; i < fights.Length; i++)
            {
                Vector2 p = OffsetOf(fights[i], centre, angle, _view.QuadSide, metrics);
                if (p.sqrMagnitude <= limit)
                {
                    overlay.AddFight(p);
                }
            }
        }

        /// <summary>
        /// The player circle's colour of tribe index <paramref name="tribe"/> (also the defeat flash's); false before the
        /// colours are bound.
        /// </summary>
        public bool TryCircleColour(int tribe, out Color32 colour)
        {
            colour = default;
            if (_colours == null)
            {
                return false;
            }

            colour = _colours.Circle(tribe);
            return true;
        }

        private void BindColours()
        {
            ReadOnlySpan<Color32> palette = _look != null ? _look.Palette : default;
            _colours = new ScannerColours(_settings, palette, TribeColours, _context?.Tribes);
            _colours.Fills.CopyTo(_fills.AsSpan());
            _colours.Outlines.CopyTo(_outlines.AsSpan());
            RectInt rect = _view.Rect;
            Populous.Core.Identity.TribeId tribe = _context?.World != null ? _context.World.LocalTribe : default;
            int local = tribe.IsNeutral ? ScannerColours.NoTribe : tribe.Index;
            _view.Overlay.Configure(new Vector2(rect.width * 0.5f, rect.height * 0.5f), (rect.width >> 4) + _settings.CirclePlus,
                _colours.Circle(local), _settings.ArrowTip, _settings.ArrowSpread, _colours.Arrow, _settings.FightSprite,
                _settings.FightPermille / 1000f);
            _drawnTurn = long.MinValue;
        }

        // Stamp masks per kind: squares, or discs with a ring of the style's outline width.
        private void BuildStamps()
        {
            const int max = ScannerDotsJob.MaxStamp;
            _fills = new NativeArray<Color32>(ScannerColours.KindCount * ScannerColours.TribeColumns, Allocator.Persistent);
            _outlines = new NativeArray<Color32>(ScannerColours.KindCount * ScannerColours.TribeColumns, Allocator.Persistent);
            _masks = new NativeArray<byte>(ScannerColours.KindCount * max * max, Allocator.Persistent);
            _sizes = new NativeArray<int>(ScannerColours.KindCount, Allocator.Persistent);
            for (int k = 0; k < ScannerColours.KindCount; k++)
            {
                ScannerDotStyle style = _settings.Dot((ScannerDotKind)k);
                if (style == null)
                {
                    continue;
                }

                int size = Math.Min(style.Size, max);
                _sizes[k] = size;
                float r = size * 0.5f, inner = r - style.Outline;
                for (int j = 0; j < size; j++)
                {
                    for (int i = 0; i < size; i++)
                    {
                        float dx = i + 0.5f - r, dy = j + 0.5f - r;
                        float d2 = (dx * dx) + (dy * dy);
                        byte m;
                        if (style.Round)
                        {
                            m = d2 > r * r ? (byte)0 : d2 > inner * inner ? (byte)2 : (byte)1;
                        }
                        else
                        {
                            bool edge = i < style.Outline || j < style.Outline || i >= size - style.Outline || j >= size - style.Outline;
                            m = edge ? (byte)2 : (byte)1;
                        }

                        _masks[(k * max * max) + (j * max) + i] = m;
                    }
                }
            }
        }

        private void SetVisible(bool visible)
        {
            if (visible != _visible)
            {
                _visible = visible;
                _view.SetVisible(visible);
            }
        }

        private static void Free<T>(ref NativeArray<T> array) where T : struct
        {
            if (array.IsCreated)
            {
                array.Dispose();
            }
        }
    }
}
