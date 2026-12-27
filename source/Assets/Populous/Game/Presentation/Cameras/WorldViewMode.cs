using System;
using Populous.Assets;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Terrain;
using Populous.Presentation.WorldView;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The World View: the 3D camera pulls out top-down and north up, the map swaps to the identical flat globe and bends into
    /// a planet (<see cref="GlobeProjection"/>), drawn with the 3D view's camera over the viewport
    /// (<see cref="GlobeRenderer"/>) while the game runs. Left drag grabs and spins it (it keeps turning on release:
    /// <see cref="FrictionModern"/>, none in the classic look), arrows / WASD turn it, the wheel zooms (fully in goes down at
    /// the centre), a right click turns it to the cell and dives there, Return (the caller's <see cref="Leave"/>) or Escape go
    /// down where it faces. On the way out and back the camera turns around the point it leaves or goes to, as the original's,
    /// so that point glides straight to its place on the screen. The planet camera's state (focus, heading, zoom) is restored
    /// on the way down, at the new focus. The caller toggles it and blocks the 3D view's input while <see cref="Active"/>.
    /// </summary>
    [DefaultExecutionOrder(60)] // after PlanetCamera (50), before TerrainView and SkyView draw (100)
    public sealed class WorldViewMode : MonoBehaviour
    {
        /// <summary>The spin's slowdown in the modern look, a share per second.</summary>
        public const float FrictionModern = 1.2f;

        /// <summary>Keys' turn, cells a second.</summary>
        public const float KeyCellsPerSecond = 24f;

        /// <summary>Smallest wheel zoom.</summary>
        public const float MinZoom = 0.6f;

        /// <summary>Largest wheel zoom; one more step in goes down.</summary>
        public const float MaxZoom = 1.6f;

        /// <summary>Longest step one frame may take, seconds (the original steps by frames, so a slow frame skips nothing).</summary>
        public const float MaxStepSeconds = 0.1f;

        private const float ZoomStep = 1.1f;
        private const float HoverPixels = 7f;

        private readonly WorldViewTransition _transition = new WorldViewTransition();
        private readonly GlobeMarkerSource _source = new GlobeMarkerSource();
        private GlobeRenderer _renderer;
        private GlobeSurface _surface;
        private MapGrid _surfaceGrid;
        private bool _surfaceStale;
        private GlobeSpin _spin;
        private PlanetCamera _planet;
        private TerrainView _terrain;
        private Camera _camera;
        private IWorldView _view;
        private TribeId _local;
        private long _collectedTick = long.MinValue;
        private Color32[] _tribeColours = Array.Empty<Color32>();

        private PlanetCameraState _saved;
        private Pose _from;
        private Pose _rest;
        private Matrix4x4 _fromProjection;
        private Matrix4x4 _restProjection;
        private Vector2 _pivot;
        private float _topDownHeight;
        private int _savedMask;
        private int _landHeading = -1;
        private bool _landed;
        private Vector2 _landedAt;
        private Vector2 _turnFrom;
        private Vector2 _turnTo;
        private float _zoom = GlobeProjection.StartZoom; // kept from one opening to the next
        private float _clock;
        private Vector2Int _hoverCell = new Vector2Int(-1, -1);
        private Vector4 _hoverKey;
        private bool _footprintShown;
        private float _scannerHeading;
        private float _baseCurvature;

        /// <summary>Where the globe's icons come from; set before the first opening.</summary>
        public IGameSprites Sprites { get; set; } = new BuiltInSprites();

        /// <summary>True from the entry until the 3D view is back.</summary>
        public bool Active => _transition.Active;

        /// <summary>The 3D view is drawn this frame: always when off, and while it shows behind or through the globe on the way in and out.</summary>
        public bool Shows3D => !_transition.Active || _transition.Frame().Shows3D;

        /// <summary>The stage.</summary>
        public WorldViewPhase Phase => _transition.Phase;

        /// <summary>The cell at the front of the globe (cells), while active.</summary>
        public Vector2 Centre => _spin != null ? _spin.Centre : Vector2.zero;

        /// <summary>
        /// What the scanner follows while active: x, y the cell at the front of the globe; z the heading (0 … 2,048), turning
        /// north up with the pull-out and back with the dive.
        /// </summary>
        public Vector3 ScannerFocus
        {
            get
            {
                Vector2 c = _spin == null ? Vector2.zero : _landed ? _landedAt : GlobeProjection.Wrap(_spin.Centre, _spin.Side);
                float t = Active ? _transition.Frame().View : 0f; // turns with the camera's heading
                return new Vector3(c.x, c.y, Mathf.Repeat(_scannerHeading * (1f - t), 2048f));
            }
        }

        /// <summary>The lit modern planet (true) or the original's flat disc.</summary>
        public bool Lit { get; set; } = true;

        /// <summary>Cloud cover on the modern planet, 0 … 1 (0 = off).</summary>
        public float Clouds { get; set; } = 0.45f;

        /// <summary>The thing under the pointer on the globe (none off the globe or between frames).</summary>
        public EntityId Hovered { get; private set; }

        /// <summary>The armed spell (−1 none): its range ring blinks around the shaman.</summary>
        public Func<int> ArmedSpell { get; set; }

        /// <summary>When it returns true the globe ignores the keyboard and mouse (the dev console is open).</summary>
        public Func<bool> InputBlocked { get; set; }

        /// <summary>
        /// When it returns true for the pointer (screen px, y up), the globe takes no click, drag start or hover there: the HUD
        /// above it has it (the message icons, F13.11.5).
        /// </summary>
        public Func<Vector2, bool> PointerBlocked { get; set; }

        /// <summary>The input, from the control map (null: the globe takes no input).</summary>
        public IGlobeInputSource InputSource { get; set; }

        /// <summary>Called when the 3D view is back (after the dive).</summary>
        public Action Left { get; set; }

        /// <summary>The markers' source (its visibility switches).</summary>
        public GlobeMarkerSource Markers => _source;

        /// <summary>How it comes and goes; a change waits for the next opening.</summary>
        public WorldViewStyle Style { get; set; }

        /// <summary>The timing (N and the stages).</summary>
        public WorldViewTransition Transition => _transition;

        /// <summary>Uses <paramref name="planet"/> (its camera) and <paramref name="terrain"/> (the map, world and sea picture).</summary>
        public void Bind(PlanetCamera planet, TerrainView terrain)
        {
            if (_terrain != null)
            {
                _terrain.Refreshed -= RefreshTerrain;
            }

            _planet = planet;
            _terrain = terrain;
            _camera = planet != null ? planet.Camera : null;
            if (_terrain != null)
            {
                _terrain.Refreshed += RefreshTerrain;
            }
        }

        /// <summary>Shows <paramref name="view"/>'s things as seen by <paramref name="local"/>; <paramref name="colours"/> by tribe index.</summary>
        public void BindWorld(IWorldView view, TribeId local, Color32[] colours)
        {
            _view = view;
            _local = local;
            _tribeColours = colours ?? Array.Empty<Color32>();
            _source.Bind(view, local);
            _collectedTick = long.MinValue;
            _renderer?.SetTribeColours(_tribeColours);
        }

        /// <summary>The land changed in <paramref name="changed"/>.</summary>
        public void RefreshTerrain(CellRegion changed)
        {
            if (_surface == null || _terrain == null || _terrain.Grid != _surfaceGrid)
            {
                return;
            }

            if (Active)
            {
                _surface.Refresh(changed);
            }
            else
            {
                _surfaceStale = true; // caught up at the next entry: no uploads for a globe nobody sees
            }
        }

        /// <summary>Starts the entry; false when it cannot show (no camera, map or world colours).</summary>
        public bool Enter() => Begin(false);

        /// <summary>
        /// Shows the globe at once, centred on the camera's focus (the original's level intro runs the entry to its end in one
        /// frame); false when it cannot show.
        /// </summary>
        public bool EnterShown() => Begin(true);

        /// <summary>
        /// From the globe: turns to <paramref name="cell"/> (cells, x / z) and goes down there, as a right click on the globe;
        /// the map camera lands with <paramref name="heading"/> (0 … 2047; −1 the one it had, as a click on the globe). False
        /// when the globe is not up.
        /// </summary>
        public bool LeaveTo(Vector2 cell, int heading = -1)
        {
            if (_transition.Phase != WorldViewPhase.Globe || _spin == null)
            {
                return false;
            }

            _landHeading = heading;

            _turnFrom = _spin.Centre;
            _turnTo = cell;
            _spin.Stop();
            _spin.Release();
            return _transition.Leave(true);
        }

        /// <summary>
        /// The zoom it opens with after closing at <paramref name="last"/>: the same, but fully in (where the wheel goes down) it
        /// starts afresh, or the next opening would be against the camera and one step of the wheel from going down again.
        /// </summary>
        public static float OpeningZoom(float last) => last >= MaxZoom - 1e-3f ? GlobeProjection.StartZoom : last;

        private bool Begin(bool shown)
        {
            if (Active || _planet == null || _camera == null || _terrain == null || _terrain.Grid == null || _terrain.World == null)
            {
                return false;
            }

            _zoom = OpeningZoom(_zoom);
            if (_renderer == null)
            {
                _renderer = GlobeRenderer.Create(Sprites);
                if (_renderer == null)
                {
                    return false;
                }

                _renderer.SetTribeColours(_tribeColours);
            }

            if (_surface == null || _surfaceGrid != _terrain.Grid)
            {
                _surface?.Dispose();
                _surface = new GlobeSurface(_terrain.Grid, _terrain.World,
                    _terrain.Look != null ? _terrain.Look.Relief : Looks.TerrainRelief.SoftwareDisp);
                _surfaceGrid = _terrain.Grid;
                _surfaceStale = false;
            }
            else if (_surfaceStale)
            {
                _surfaceStale = false;
                _surface.Refresh(CellRegion.Whole(_terrain.Grid.Metrics));
            }

            _renderer.Bind(_surface, _terrain.WaterTexture, _terrain.SeaMask);
            _footprintShown = false;
            _saved = _planet.State;
            _baseCurvature = _terrain.CurvatureAt128;
            float heading = _saved.Heading & 2047;
            _scannerHeading = heading > 1024f ? heading - 2048f : heading; // the short way to north
            Transform eye = _camera.transform;
            _from = new Pose(eye.position, eye.rotation);
            _fromProjection = _camera.projectionMatrix;
            _pivot = new Vector2(_saved.FocusX / (float)MapMetrics.UnitsPerCell, _saved.FocusZ / (float)MapMetrics.UnitsPerCell);
            float side = _terrain.Grid.Metrics.CellsPerSide;
            _spin = new GlobeSpin(side, _pivot) { Friction = Lit ? FrictionModern : 0f };
            _landed = false;
            _landHeading = -1;
            _hoverCell = new Vector2Int(-1, -1);
            Hovered = default;
            float pixelsPerCell = GlobeProjection.PixelsPerCellAtCentre(GlobeProjection.RadiusPixels(_camera.pixelHeight, 1f), GlobeProjection.HalfCells(side));
            _topDownHeight = _camera.pixelHeight / (2f * pixelsPerCell * Mathf.Tan(0.5f * _camera.fieldOfView * Mathf.Deg2Rad));
            _savedMask = _camera.cullingMask;
            _collectedTick = long.MinValue;
            _transition.Style = Style;
            if (shown)
            {
                _transition.EnterShown();
            }
            else
            {
                _transition.Enter();
            }

            Collect();
            return true;
        }

        /// <summary>Goes down where the globe faces (Return); only from the globe.</summary>
        public void Leave() => _transition.Leave(false);

        /// <summary>Ends it at once, wherever it is (a new level or match): the camera and its input are given back unchanged.</summary>
        public void Stop()
        {
            if (Active)
            {
                _transition.Cancel();
                Finish();
            }

            _view = null;
        }

        private void Update()
        {
            if (!Active)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStepSeconds); // a hitch (a level load) slows it, never skips a stage
            _clock += dt;
            WorldViewPhase before = _transition.Phase;
            WorldViewFrame frame = _transition.Step(dt);
            if (frame.Phase == WorldViewPhase.Globe)
            {
                ReadInput(dt);
                _spin.Step(dt);
            }
            else
            {
                Hovered = default;
                _hoverCell = new Vector2Int(-1, -1);
                _hoverKey = default;
            }

            frame = _transition.Frame();
            if (frame.Phase == WorldViewPhase.TurnTo || (TurnsGlobe && frame.Phase == WorldViewPhase.SwapOut && !_landed))
            {
                _spin.MoveTo(_turnFrom + (GlobeProjection.WrapDelta(_turnFrom, _turnTo, _spin.Side) * frame.Turn));
            }

            if (!_landed && (frame.Phase == WorldViewPhase.SwapOut || frame.Phase == WorldViewPhase.Dive || frame.Phase == WorldViewPhase.Off))
            {
                if (TurnsGlobe)
                {
                    _spin.MoveTo(_turnTo); // a long frame may have skipped the end of the turn
                }

                Land();
            }

            bool pulse = _source.Pulsing || (_source.Arrivals != null && _source.Arrivals.Any); // E7: the arrival ring grows in real time
            if (_view != null && (_view.Tick != _collectedTick || pulse) && frame.Effects > 0f)
            {
                Collect();
            }

            if (frame.Phase == WorldViewPhase.Off && before != WorldViewPhase.Off)
            {
                Finish();
            }
        }

        // A soft fade keeps the globe as it is and only the land below goes to the cell.
        private bool TurnsGlobe => _transition.TurnsFirst && _transition.Style == WorldViewStyle.Full;

        private void LateUpdate()
        {
            if (!Active || _camera == null)
            {
                return;
            }

            WorldViewFrame frame = _transition.Frame();
            Vector2 pivot = _landed ? _landedAt : _pivot;
            // Both views share the swap's scale: the top-down camera this much closer, the flat globe this much larger.
            float scale = 1f + (frame.Approach * WorldViewTransition.SwapZoom);
            Pose start = _landed ? _rest : _from;
            Matrix4x4 projection = _landed ? _restProjection : _fromProjection;
            float t = frame.Camera;
            Quaternion turned = PullOutRotation(start.rotation, frame.View);
            _camera.transform.SetPositionAndRotation(
                OrbitPosition(start, turned, new Vector3(pivot.x, 0f, pivot.y), _topDownHeight / scale, t), turned);
            projection.m12 = Mathf.Lerp(projection.m12, 0f, t); // the pivot's offset below the centre goes
            _camera.projectionMatrix = projection;
            _camera.cullingMask = frame.Shows3D ? _savedMask | (1 << GlobeRenderer.Layer) : 1 << GlobeRenderer.Layer;
            if (_terrain != null && _baseCurvature > 0f)
            {
                // The original's preset 4 is flat: the map unbends as the camera pulls out, so the swap to the flat globe matches
                // (the planet camera does not reapply its radius while the World View holds its input).
                _terrain.CurvatureAt128 = t >= 0.999f ? 0f : _baseCurvature / (1f - t);
            }

            if (frame.Globe <= 0f && frame.Space <= 0f)
            {
                return;
            }

            float side = _spin.Side;
            float halfCells = GlobeProjection.HalfCells(side);
            float radius = GlobeProjection.RadiusPixels(_camera.pixelHeight, _zoom);
            float flat = GlobeProjection.PixelsPerCellAtCentre(GlobeProjection.RadiusPixels(_camera.pixelHeight, 1f), halfCells) * scale;
            float disc = _terrain != null ? Mathf.Max(1f, _terrain.ViewDisc.RadiusCells) : halfCells;
            Color hover = _tribeColours.Length > 0 && !_local.IsNeutral && _local.Index < _tribeColours.Length
                ? (Color)_tribeColours[_local.Index] : Color.white;
            var state = new GlobeDrawState
            {
                Centre = _spin.Centre,
                Side = side,
                Radius = radius,
                Bend = frame.Bend,
                FlatPixelsPerCell = flat,
                DiscCells = Mathf.Lerp(disc, halfCells + 1f, frame.Bend),
                Lit = Lit,
                Clouds = Clouds,
                GlobeAlpha = frame.Globe,
                Space = frame.Space,
                Effects = frame.Effects,
                Time = _clock,
                StarShift = -_spin.Travelled * GlobeProjection.PixelsPerCellAtCentre(radius, halfCells),
                Hover = _hoverCell,
                HoverColour = hover,
                MarkerScale = Mathf.Max(1f, _camera.pixelHeight / 480f),
                SpaceBehind = frame.SpaceBehind,
            };
            _renderer.Draw(_camera, state);
        }

        // The globe's input.
        private void ReadInput(float dt)
        {
            if (InputBlocked != null && InputBlocked())
            {
                _spin.Release();
                return;
            }

            if (InputSource == null)
            {
                return;
            }

            GlobeInputSnapshot input = InputSource.Read();
            if (input.Leave)
            {
                _transition.Leave(false);
                return;
            }

            _spin.Turn(input.Spin * KeyCellsPerSecond, dt);

            if (!input.HasPointer)
            {
                return;
            }

            Vector2 p = input.Pointer;
            if (PointerBlocked != null && PointerBlocked(p))
            {
                // Over the HUD's icons: no new grab, pick or hover; a drag already held keeps turning the globe.
                if (_spin.Grabbed)
                {
                    if (input.GrabHeld)
                    {
                        _spin.Drag(p, GlobeProjection.PixelsPerCellAtCentre(GlobeProjection.RadiusPixels(_camera.pixelHeight, _zoom),
                            GlobeProjection.HalfCells(_spin.Side)), dt);
                    }
                    else
                    {
                        _spin.Release();
                    }
                }

                Hovered = default;
                _hoverCell = new Vector2Int(-1, -1);
                _hoverKey = default;
                return;
            }

            Rect viewport = _camera.pixelRect;
            Vector2 fromCentre = p - viewport.center;
            float halfCells = GlobeProjection.HalfCells(_spin.Side);
            float radius = GlobeProjection.RadiusPixels(_camera.pixelHeight, _zoom);
            bool onViewport = viewport.Contains(p);
            if (input.GrabPressed && onViewport)
            {
                _spin.Grab(p);
            }

            if (_spin.Grabbed)
            {
                if (input.GrabHeld)
                {
                    _spin.Drag(p, GlobeProjection.PixelsPerCellAtCentre(radius, halfCells), dt);
                }
                else
                {
                    _spin.Release();
                }
            }

            float wheel = input.Wheel;
            if (onViewport && wheel != 0f)
            {
                if (wheel > 0f && _zoom >= MaxZoom - 1e-3f)
                {
                    _transition.Leave(false); // fully in: down at the centre
                    return;
                }

                _zoom = Mathf.Clamp(_zoom * (wheel > 0f ? ZoomStep : 1f / ZoomStep), MinZoom, MaxZoom);
            }

            bool onGlobe = GlobeProjection.TryCellOf(fromCentre, _spin.Centre, _spin.Side, radius, out Vector2 cell);
            _hoverCell = onGlobe && onViewport ? new Vector2Int(Mathf.FloorToInt(cell.x), Mathf.FloorToInt(cell.y)) : new Vector2Int(-1, -1);
            // The marker search (all markers) only when the pointer, the globe or the markers moved.
            var hoverKey = new Vector4(p.x, p.y, _spin.Centre.x + _spin.Centre.y * 4096f, radius + _collectedTick);
            if (hoverKey != _hoverKey)
            {
                _hoverKey = hoverKey;
                Hovered = onGlobe && onViewport ? MarkerAt(fromCentre, cell, radius, halfCells) : default;
            }

            if (input.PickPressed && onGlobe && onViewport)
            {
                LeaveTo(cell);
            }
        }

        // The marker nearest the pointer within a few pixels (people before buildings and trees: they come last in the list).
        private EntityId MarkerAt(Vector2 fromCentre, Vector2 cell, float radius, float halfCells)
        {
            ReadOnlySpan<GlobeMarker> markers = _source.List;
            float reach = HoverPixels * Mathf.Max(1f, _camera.pixelHeight / 480f);
            float best = reach * reach;
            int found = -1;
            float side = _spin.Side;
            // The cells the reach spans at the pointer: cells shrink on screen towards the rim (radially as R·cos θ·dθ/dd,
            // around as R·sin θ / d), so the window grows there.
            float d = GlobeProjection.WrapDelta(_spin.Centre, cell, side).magnitude;
            float theta = GlobeProjection.AngleOf(d, halfCells);
            float q = d / halfCells;
            float radial = radius * Mathf.Cos(theta) * (2f / halfCells) / (1f + (q * q));
            float around = d > 1e-3f ? radius * Mathf.Sin(theta) / d : radial;
            float window = Mathf.Clamp((reach / Mathf.Max(1e-3f, Mathf.Min(radial, around))) + 1f, 3f, halfCells);
            for (int i = 0; i < markers.Length; i++)
            {
                if (!_source.HasThing(i))
                {
                    continue;
                }

                Vector2 at = markers[i].Position;
                Vector2 near = GlobeProjection.WrapDelta(cell, at, side);
                if (Mathf.Abs(near.x) > window || Mathf.Abs(near.y) > window)
                {
                    continue;
                }

                Vector2 screen = GlobeProjection.ScreenOf(GlobeProjection.WrapDelta(_spin.Centre, at, side), halfCells, radius);
                float gap = (screen - fromCentre).sqrMagnitude;
                if (gap <= best)
                {
                    best = gap;
                    found = i;
                }
            }

            return found >= 0 ? _source.EntityAt(found) : default;
        }

        private void Collect()
        {
            if (_view == null || _renderer == null)
            {
                return;
            }

            _collectedTick = _view.Tick;
            _source.Collect(ArmedSpell != null ? ArmedSpell() : -1);
            _renderer.SetMarkers(_source.Markers, _source.Count);
            _renderer.SetCircles(_source.Circles);
            if (_source.FootprintChanged || !_footprintShown)
            {
                _footprintShown = _renderer.SetFootprint(_source.Footprint);
            }
        }

        /// <summary>
        /// The camera's turn at <paramref name="view"/> (0 <paramref name="start"/> … 1 straight down, north up): its pitch and
        /// its heading each move linearly and together (the heading the short way), as the original's preset blend and heading
        /// step, so it turns at a steady speed with no swing.
        /// </summary>
        internal static Quaternion PullOutRotation(Quaternion start, float view)
        {
            view = Mathf.Clamp01(view);
            Vector3 forward = start * Vector3.forward;
            // Forward plus up points the camera's heading on the ground for any pitch from level to straight down.
            Vector3 ahead = forward + (start * Vector3.up);
            float yaw = (ahead.x * ahead.x) + (ahead.z * ahead.z) > 1e-8f ? Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg : 0f;
            float pitch = Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Quaternion.Euler(Mathf.Lerp(pitch, 90f, view), Mathf.LerpAngle(yaw, 0f, view), 0f);
        }

        /// <summary>
        /// Where the eye stands at <paramref name="t"/> (0 <paramref name="start"/> … 1 <paramref name="height"/> over
        /// <paramref name="focus"/>) when it looks along <paramref name="turned"/>: around the focus, whose place in the view
        /// goes straight and at a steady speed from the start's to the centre (the original turns its view around the focus
        /// too).
        /// </summary>
        internal static Vector3 OrbitPosition(Pose start, Quaternion turned, Vector3 focus, float height, float t)
        {
            Vector3 seen = Quaternion.Inverse(start.rotation) * (focus - start.position);
            return focus - (turned * Vector3.Lerp(seen, new Vector3(0f, 0f, height), t));
        }

        // At the swap back: the planet camera goes to the globe's centre with its saved heading and zoom; the dive ends at its pose.
        private void Land()
        {
            _landed = true;
            Vector2 centre = GlobeProjection.Wrap(_transition.TurnsFirst ? _turnTo : _spin.Centre, _spin.Side);
            _landedAt = centre;
            PlanetCameraState state = _saved;
            if (_landHeading >= 0)
            {
                state.Heading = _landHeading & 2047; // a message's way back (F13.11.5)
                state.TurnSpeed = 0f;
            }

            state.FocusX = Mathf.RoundToInt(centre.x * MapMetrics.UnitsPerCell);
            state.FocusZ = Mathf.RoundToInt(centre.y * MapMetrics.UnitsPerCell);
            state.ForwardSpeed = 0f;
            state.SideSpeed = 0f;
            _planet.SetState(state);
            Transform eye = _camera.transform;
            _rest = new Pose(eye.position, eye.rotation);
            _restProjection = _camera.projectionMatrix;
        }

        private void Finish()
        {
            if (_camera != null)
            {
                _camera.cullingMask = _savedMask;
            }

            if (_terrain != null && _baseCurvature > 0f)
            {
                _terrain.CurvatureAt128 = _baseCurvature;
            }

            if (_planet != null)
            {
                _planet.SetState(_planet.State); // the projection and the pose, as the planet camera shows them
            }

            Hovered = default;
            Left?.Invoke();
        }

        private void OnDestroy()
        {
            if (Active)
            {
                _transition.Cancel();
                Finish();
            }

            if (_terrain != null)
            {
                _terrain.Refreshed -= RefreshTerrain;
            }

            _renderer?.Dispose();
            _surface?.Dispose();
            _source.Dispose();
        }
    }
}
