using System;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Presentation.Looks;
using Populous.Presentation.Planet;
using Populous.Presentation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The original's planet camera. It runs <see cref="PlanetCameraController"/> every frame from its
    /// <see cref="InputSource"/> (the control map), then shows the state: the view preset for the current zoom gives the field
    /// of view, the tilt, the eye distance, the view disc and the curvature; the Unity camera sits that far behind the pivot
    /// (the focus at sea level) with the pivot 16 pixels below the screen centre; the terrain and the sky follow the pivot.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)] // before TerrainView and SkyView draw (order 100)
    public sealed class PlanetCamera : MonoBehaviour
    {
        [SerializeField]
        private PlanetCameraSettings _settings = new PlanetCameraSettings();

        private PlanetCameraController _controller;
        private PlanetCameraState _state;
        private PlanetCameraDrag _drag;
        private MapMetrics _metrics;
        private UnityEngine.Camera _camera;
        private TerrainView _terrain;
        private SkyView _sky;
        private float _headingFraction; // a slow turn's heading between steps (SetLook), drawing only
        private CameraShake _shake;
        private bool _hadInput;

        /// <summary>Tuning; changes apply from the next update.</summary>
        public PlanetCameraSettings Settings => _settings;

        /// <summary>Where the keyboard and mouse come from each frame; null drives the camera only through <see cref="Step"/>.</summary>
        public IPlanetCameraInputSource InputSource { get; set; }

        /// <summary>The current state.</summary>
        public PlanetCameraState State => _state;

        /// <summary>The view preset in use (interpolated for the current zoom).</summary>
        public ViewPreset View { get; private set; }

        /// <summary>The screen mode in use from <see cref="PlanetCameraSettings.PresetsByScreen"/>, or −1 for the original's view.</summary>
        public int ScreenMode { get; private set; } = -1;

        /// <summary>
        /// The effects' knock this turn (<see cref="CameraShake"/>; the bootstrap hands on the effect view's): shown on top of the
        /// state (pivot and heading), never written into it. Setting a new one shows it at once.
        /// </summary>
        public CameraShake Shake
        {
            get => _shake;
            set
            {
                if (_shake.SameAs(in value))
                {
                    return;
                }

                _shake = value;
                Apply();
            }
        }

        /// <summary>
        /// Counts the moves asked of the camera from outside (<see cref="FocusOn"/>, <see cref="PanTo"/>, <see cref="SetState"/>):
        /// the spectator director tells its own moves from a click on a message or the scanner (plan F19.7 PR B).
        /// </summary>
        public int Moves { get; private set; }

        /// <summary>
        /// True when the player moved, turned, zoomed or tilted the camera (keys, edges, drag, wheel) since the last call; clears it.
        /// </summary>
        public bool TakeInput()
        {
            bool had = _hadInput;
            _hadInput = false;
            return had;
        }

        /// <summary>The Unity camera this drives, or null before <see cref="Bind"/>.</summary>
        public UnityEngine.Camera Camera => _camera;

        /// <summary>
        /// Starts the camera on a map: at the level's camera start, else <paramref name="fallbackCell"/>. The terrain and
        /// the sky are optional.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> is null.</exception>
        public void Bind(in MapMetrics metrics, in CameraStart start, CellCoord fallbackCell, UnityEngine.Camera camera,
            TerrainView terrain, SkyView sky)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _metrics = metrics;
            _terrain = terrain;
            _sky = sky;
            _controller = new PlanetCameraController(_settings, metrics);
            _state = _controller.Start(start, fallbackCell);
            Apply();
        }

        /// <summary>Moves the camera by <paramref name="deltaSeconds"/> with <paramref name="intent"/> and shows the result.</summary>
        public void Step(in PlanetCameraIntent intent, float deltaSeconds)
        {
            if (_controller == null)
            {
                return;
            }

            _controller.Step(ref _state, intent, deltaSeconds);
            Apply();
        }

        /// <summary>Jumps the camera to <paramref name="point"/> (a command group, F6.6) and shows it.</summary>
        public void FocusOn(WorldCoord point)
        {
            if (_controller == null)
            {
                return;
            }

            _controller.FocusOn(ref _state, point);
            Moves++;
            Apply();
        }

        /// <summary>True while a <see cref="PanTo"/> glide runs.</summary>
        public bool Panning => _controller != null && _controller.Panning;

        /// <summary>
        /// Glides the camera to <paramref name="point"/> as the original's "zoom to" (<see cref="CameraPan"/>);
        /// <paramref name="speedPermille"/> below 1000 glides slower (the spectator's near shots).
        /// </summary>
        public void PanTo(WorldCoord point, int heading = -1, int speedPermille = 1000)
        {
            _controller?.PanTo(ref _state, point, heading, speedPermille);
            Moves++;
        }

        /// <summary>The view's heading (0 … 2,047) and zoom (−<see cref="PlanetCameraController.MaxZoom"/> … +).</summary>
        public int Heading => _state.Heading;

        /// <summary>The zoom, −<see cref="PlanetCameraController.MaxZoom"/> (far) … <see cref="PlanetCameraController.MaxZoom"/> (near).</summary>
        public int Zoom => _state.Zoom;

        /// <summary>
        /// Turns and zooms the view without stopping a glide and without counting as a move from outside (the spectator's slow
        /// turn and per-shot zoom).
        /// </summary>
        /// <param name="headingFraction">How far past <paramref name="heading"/> the view is turned (−1 … 1 step): drawn, so a
        /// slow turn is smooth instead of a step every few frames.</param>
        public void SetLook(int heading, int zoom, float headingFraction = 0f)
        {
            if (_controller == null)
            {
                return;
            }

            _headingFraction = Mathf.Clamp(headingFraction, -1f, 1f);
            _state.Heading = heading & 2047;
            _state.Zoom = Mathf.Clamp(zoom, -PlanetCameraController.MaxZoom, PlanetCameraController.MaxZoom);
            Apply();
        }

        /// <summary>
        /// Moves the view's centre to <paramref name="point"/> without counting as a move from outside (the spectator's flyby);
        /// a glide stops.
        /// </summary>
        public void SetFocus(WorldCoord point)
        {
            if (_controller == null)
            {
                return;
            }

            _controller.FocusOn(ref _state, point);
            Apply();
        }

        /// <summary>Puts the camera at <paramref name="state"/> (for tools and tests) and shows it.</summary>
        public void SetState(in PlanetCameraState state)
        {
            _controller?.StopPan();
            _state = state;
            _headingFraction = 0f;
            Moves++;
            Apply();
        }

        private void Update()
        {
            if (_controller == null || InputSource == null || !InputSource.TryRead(out PlanetCameraInputSnapshot input))
            {
                return;
            }

            PlanetCameraIntent intent = PlanetCameraInput.Build(input, _settings, ref _drag);
            _hadInput |= intent.Forward != 0 || intent.Side != 0 || intent.Turn != 0 || intent.Zoom != 0 || intent.Tilt != 0
                || intent.Dragging || intent.ZoomNotches != 0f || intent.TiltNotches != 0f;
            _controller.Step(ref _state, intent, Time.unscaledDeltaTime);
            Apply();
        }

        private void Apply()
        {
            if (_camera == null)
            {
                return;
            }

            PlanetCameraSettings s = _settings;
            int screenWidth = Mathf.Max(1, _camera.pixelWidth);
            int screenHeight = Mathf.Max(1, _camera.pixelHeight);
            ViewPresetTable table = s.PresetsByScreen;
            ScreenMode = table != null ? table.ModeFor(screenWidth, screenHeight) : -1;
            ViewPresetMode mode = ScreenMode >= 0 ? table.Modes[ScreenMode] : null;
            ViewPreset view = mode != null
                ? s.ViewFor(_state, mode.Normal, mode.ZoomPositive, mode.ZoomNegative)
                : s.ViewFor(_state, s.Normal, s.ZoomPositive, s.ZoomNegative);
            View = view;

            float unitsPerCell = MapMetrics.UnitsPerCell;
            var pivot = new Vector3((_state.FocusX + _shake.X) / unitsPerCell, 0f, (_state.FocusZ + _shake.Z) / unitsPerCell);
            Quaternion rotation = Quaternion.Euler(view.PitchDegrees, (_state.Heading + _headingFraction + _shake.Heading) * (360f / 2048f), 0f);
            Transform cameraTransform = _camera.transform;
            cameraTransform.SetPositionAndRotation(pivot - (rotation * Vector3.forward * view.EyeDistanceCells), rotation);

            // The original's view is 480 pixels high, scaled to the screen; a 1.5 mode keeps its focal length in pixels.
            _camera.fieldOfView = mode != null ? view.VerticalFieldOfViewAt(screenHeight) : view.VerticalFieldOfView;
            _camera.ResetProjectionMatrix();
            Matrix4x4 projection = _camera.projectionMatrix;
            projection.m12 += mode != null
                ? 2f * mode.PivotBelowCentre / screenHeight
                : 2f * s.PivotBelowCentre / 480f;                      // the pivot sits below the screen centre
            _camera.projectionMatrix = projection;

            if (_terrain != null)
            {
                _terrain.Focus = new Vector2(pivot.x, pivot.z);
                _terrain.CurvatureAt128 = view.CurvatureRadiusAt128;
                // F3.22: the classic look draws up to the horizon with a soft rim; the software look keeps the preset's disc.
                bool horizon = _terrain.Look != null && _terrain.Look.DrawnArea == DrawnArea.Horizon;
                float halfWidth = 0.5f * UnityEngine.Camera.VerticalToHorizontalFieldOfView(_camera.fieldOfView, _camera.aspect);
                _terrain.ViewDisc = new ViewDisc(horizon ? HorizonRadius.For(view, _terrain.Curvature, halfWidth) : view.ViewRadius);
                _terrain.RimCells = horizon ? HorizonRadius.RimCells : 0;

                // F3.26: the classic look fits the sky to the planet's rim. The software look keeps the original's row
                // (or the rim, when the distance zoom or the tilt puts it lower), and both fill behind the planet, so the
                // disc's edge never shows the clear colour, at the sides either.
                if (_sky != null)
                {
                    Transform eye = _camera.transform;
                    Matrix4x4 viewProjection = _camera.projectionMatrix * _camera.worldToCameraMatrix;
                    float row = PlanetHorizon.RimRowFromTop(viewProjection, _terrain.Focus, _terrain.Curvature,
                        eye.right, eye.up, eye.forward, _terrain.ViewDisc.RadiusCells, screenHeight);
                    if (_sky.UsesLayers)
                    {
                        // F3.27: the 1.5's sky rectangle, as tall as the mode's clear lines; with the distance zoom and the
                        // tilt it moves with the rim, so the same part of the sky shows as in the normal view.
                        ViewPreset normal = mode != null ? mode.Normal : s.Normal;
                        float rectangle = SkyRows(mode, screenHeight);
                        if (s.ZoomStyle == ZoomStyle.Distance)
                        {
                            float normalRow = NormalRimRow(normal, pivot, projection, halfWidth, horizon, screenHeight);
                            rectangle += row - normalRow;
                        }

                        _sky.SetLayersRectangle(Mathf.Clamp(rectangle, 0f, screenHeight), row, screenHeight);
                    }
                    else
                    {
                        float rowOf480 = row * 480f / screenHeight;
                        _sky.FitToRim(horizon ? rowOf480 : Mathf.Max(rowOf480, _sky.FixedHorizonRow));
                    }
                }
            }

            if (_sky != null)
            {
                _sky.Follow(_state.FocusX, _state.FocusZ, _state.Heading, _metrics.WorldUnits, _headingFraction);
            }
        }

        // The sky rectangle's height in screen rows: the mode's clear lines with the preset zoom, else the fixed row.
        private float SkyRows(ViewPresetMode mode, int screenHeight)
        {
            int rows = mode != null ? mode.SkyRowsFor(_state.ZoomLevel, _settings.ZoomStyle == ZoomStyle.Presets) : -1;
            return rows >= 0 ? rows * (screenHeight / (float)Mathf.Max(1, mode.Height)) : _sky.FixedHorizonRow * screenHeight / 480f;
        }

        // Where the rim would be in the normal view (no zoom, the preset's tilt) from the same pivot and heading.
        private float NormalRimRow(in ViewPreset normal, Vector3 pivot, in Matrix4x4 projection, float halfWidth, bool horizon,
            int screenHeight)
        {
            Quaternion rotation = Quaternion.Euler(normal.PitchDegrees, (_state.Heading + _headingFraction) * (360f / 2048f), 0f);
            Vector3 eye = pivot - (rotation * Vector3.forward * normal.EyeDistanceCells);
            Matrix4x4 worldToCamera = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, rotation, Vector3.one).inverse;
            PlanetCurvature curvature = _terrain.Curvature;
            float radius = horizon ? HorizonRadius.For(normal, curvature, halfWidth) : normal.ViewRadius;
            return PlanetHorizon.RimRowFromTop(projection * worldToCamera, _terrain.Focus, curvature,
                rotation * Vector3.right, rotation * Vector3.up, rotation * Vector3.forward, radius, screenHeight);
        }
    }
}
