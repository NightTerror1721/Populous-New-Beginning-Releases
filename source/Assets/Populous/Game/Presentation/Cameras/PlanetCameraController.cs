using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The planet camera's motion, as the original's player camera: a held key sets a speed per second (15 cells, 640 angle
    /// steps, × 4 in fast mode), a released one glides to a stop by the <i>Scroll Momentum</i> factor; the pivot moves along
    /// the heading and its right angle and wraps around the map. Runs once per frame with the frame's time. Presentation only
    /// (the simulation never reads the camera), so it may use float. No allocation.
    /// </summary>
    public sealed class PlanetCameraController
    {
        /// <summary>Largest zoom value (1,024 · 8).</summary>
        public const int MaxZoom = ViewPreset.ZoomRange * 8;

        private readonly PlanetCameraSettings _settings;
        private readonly MapMetrics _metrics;
        private readonly CameraPan _pan = new CameraPan();
        private int _panHeadingFrom;
        private int _panHeadingTurn;

        /// <summary>A controller for a map of <paramref name="metrics"/>.</summary>
        public PlanetCameraController(PlanetCameraSettings settings, in MapMetrics metrics)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _metrics = metrics;
        }

        /// <summary>
        /// The camera at the start of a level: the level's camera cell (its corner, as the original stores it) and
        /// heading, else <paramref name="fallbackCell"/> (the human tribe's start) and heading 0.
        /// </summary>
        public PlanetCameraState Start(in CameraStart start, CellCoord fallbackCell)
        {
            CellCoord cell = start.Cell ?? fallbackCell;
            cell = _metrics.WrapCell(cell.X, cell.Z);
            return new PlanetCameraState
            {
                FocusX = cell.X << MapMetrics.UnitsPerCellShift,
                FocusZ = cell.Z << MapMetrics.UnitsPerCellShift,
                Heading = start.Heading?.Steps ?? 0,
                TiltSteps = _settings.Normal.TiltSteps,
            };
        }

        /// <summary>
        /// Jumps the pivot to <paramref name="point"/> (the original's "zoom to", plan F6.6): heading, zoom and tilt stay,
        /// and the glide stops so the camera does not drift away from it.
        /// </summary>
        public void FocusOn(ref PlanetCameraState state, WorldCoord point)
        {
            WorldCoord wrapped = _metrics.Wrap(point);
            state.FocusX = wrapped.UnitsX;
            state.FocusZ = wrapped.UnitsZ;
            state.ForwardSpeed = 0f;
            state.SideSpeed = 0f;
            _pan.Stop();
        }

        /// <summary>Stops a <see cref="PanTo"/> where it is.</summary>
        public void StopPan() => _pan.Stop();

        /// <summary>A "zoom to" pan is under way (<see cref="PanTo"/>).</summary>
        public bool Panning => _pan.Active;

        /// <summary>
        /// Glides the pivot to <paramref name="point"/> as the original's "zoom to" (<see cref="CameraPan"/>, the shortest way
        /// round the map): heading, zoom and tilt stay; moving the camera stops it. Played by <see cref="Step"/>.
        /// </summary>
        public void PanTo(ref PlanetCameraState state, WorldCoord point, int heading = -1, int speedPermille = 1000)
        {
            // A heading (0 … 2,047) turns the shortest way over the same frames.
            _panHeadingFrom = state.Heading;
            _panHeadingTurn = heading < 0 ? 0 : (int)Shortest(heading - state.Heading, 2048);
            state.TurnSpeed = heading < 0 ? state.TurnSpeed : 0f;
            WorldCoord wrapped = _metrics.Wrap(point);
            int units = _metrics.WorldUnits;
            float dx = Shortest(wrapped.UnitsX - state.FocusX, units);
            float dz = Shortest(wrapped.UnitsZ - state.FocusZ, units);
            state.ForwardSpeed = 0f;
            state.SideSpeed = 0f;
            _pan.Start(state.FocusX, state.FocusZ, dx, dz, _settings, speedPermille);
            if (!_pan.Active)
            {
                FocusOn(ref state, point);
                state.Heading = (_panHeadingFrom + _panHeadingTurn) & Angle.StepMask;
            }
        }

        private static float Shortest(int delta, int period)
        {
            int d = Mod(delta, period);
            return d > period / 2 ? d - period : d;
        }

        /// <summary>Longest frame the camera integrates at once (the original switches to fixed steps below 20 fps).</summary>
        public const float MaxStepSeconds = 1f / 20f;

        // Speeds below these stop: a glide that no longer moves a unit or a step per second is over.
        private const float StopUnitsPerSecond = 1f;

        /// <summary>
        /// Moves <paramref name="state"/> by <paramref name="deltaSeconds"/> (at most <see cref="MaxStepSeconds"/>) with
        /// <paramref name="intent"/>: a held key sets its speed, a released one lets it glide with the momentum (plan F3.23).
        /// </summary>
        public void Step(ref PlanetCameraState state, in PlanetCameraIntent intent, float deltaSeconds)
        {
            PlanetCameraSettings s = _settings;
            float dt = deltaSeconds <= 0f ? 0f : Math.Min(deltaSeconds, MaxStepSeconds);
            float glide = s.Momentum ? (float)Math.Pow(s.MomentumFactorPerFrame, s.MomentumFrameRate * dt) : 0f;
            float fast = intent.Fast ? s.FastFactor : 1f;

            // Turning and zooming do not.
            if (_pan.Active && (intent.Forward != 0 || intent.Side != 0 || intent.Dragging))
            {
                _pan.Stop();
            }
            else if (_pan.Active)
            {
                float t = _pan.Advance(dt * s.PanFramesPerSecond);
                int units0 = _metrics.WorldUnits;
                state.FocusX = Mod((int)Math.Round(_pan.FromX + (_pan.DeltaX * t)), units0);
                state.FocusZ = Mod((int)Math.Round(_pan.FromZ + (_pan.DeltaZ * t)), units0);
                if (_panHeadingTurn != 0)
                {
                    state.Heading = (_panHeadingFrom + (int)Math.Round(_panHeadingTurn * t)) & Angle.StepMask;
                }
            }
            float move = s.MoveCellsPerSecond * MapMetrics.UnitsPerCell * fast; // fast mode moves faster, never turns faster

            state.ForwardSpeed = Drive(state.ForwardSpeed, intent.Forward, move, glide);
            state.SideSpeed = Drive(state.SideSpeed, intent.Side, move, glide);
            state.TurnSpeed = Drive(state.TurnSpeed, intent.Turn, s.TurnStepsPerSecond, glide);
            state.ZoomSpeed = Drive(state.ZoomSpeed, intent.Zoom, s.ZoomUnitsPerSecond, glide);
            state.TiltSpeed = Drive(state.TiltSpeed, intent.Tilt, s.TiltDegreesPerSecond * (2048f / 360f), glide);

            // A mouse drag moves by its own amount; its speed is kept so the momentum carries on after release.
            if (dt > 0f && intent.Dragging)
            {
                state.TurnSpeed = intent.DragTurnSteps / dt;
                state.ForwardSpeed = intent.DragForwardUnits / dt;
                state.SideSpeed = intent.DragSideUnits / dt;
            }

            // Heading: whole steps, the fraction carried.
            state.CarryHeading += state.TurnSpeed * dt;
            int turn = (int)state.CarryHeading;
            state.CarryHeading -= turn;
            state.Heading = (state.Heading + turn) & Angle.StepMask;

            // Position along the heading (forward is (sin, cos); right is a quarter turn clockwise: (cos, −sin)).
            Angle heading = Angle.FromSteps(state.Heading);
            float sin = heading.Sin().Raw / 65536f;
            float cos = heading.Cos().Raw / 65536f;
            state.CarryX += ((state.ForwardSpeed * sin) + (state.SideSpeed * cos)) * dt;
            state.CarryZ += ((state.ForwardSpeed * cos) - (state.SideSpeed * sin)) * dt;
            int dx = (int)state.CarryX;
            int dz = (int)state.CarryZ;
            state.CarryX -= dx;
            state.CarryZ -= dz;
            int units = _metrics.WorldUnits;
            state.FocusX = Mod(state.FocusX + dx, units);
            state.FocusZ = Mod(state.FocusZ + dz, units);

            state.CarryZoom += (state.ZoomSpeed * dt) + (intent.ZoomNotches * s.ZoomUnitsPerNotch);
            int zoom = (int)state.CarryZoom;
            state.CarryZoom -= zoom;
            state.Zoom = Clamp(state.Zoom + zoom, -MaxZoom, MaxZoom);
            if (state.Zoom == MaxZoom || state.Zoom == -MaxZoom)
            {
                state.CarryZoom = 0f;
            }

            // Tilt between the two limits (steps fall as the view looks further down).
            int lowest = PlanetCameraSettings.TiltStepsOf(s.MaxTiltDegrees);
            int highest = PlanetCameraSettings.TiltStepsOf(s.MinTiltDegrees);
            state.CarryTilt += (state.TiltSpeed * dt) - (intent.TiltNotches * s.TiltStepsPerNotch);
            int tilt = (int)state.CarryTilt;
            state.CarryTilt -= tilt;
            if (state.TiltSteps != 0)
            {
                state.TiltSteps = Clamp(state.TiltSteps - tilt, Math.Min(lowest, highest), Math.Max(lowest, highest));
            }

            state.SecondsWithoutZoom = intent.Zoom != 0 || intent.ZoomNotches != 0f ? 0f : state.SecondsWithoutZoom + dt;

            // The original's return to neutral; the distance zoom keeps the player's choice (plan Q25).
            bool moving = state.ForwardSpeed != 0f || state.SideSpeed != 0f || state.TurnSpeed != 0f;
            if (s.ZoomStyle == ZoomStyle.Presets && moving && state.SecondsWithoutZoom > s.ZoomIdleSeconds && state.Zoom != 0)
            {
                int step = Math.Min(Math.Abs(state.Zoom), Math.Max(1, (int)(s.ZoomReturnPerSecond * dt)));
                state.Zoom -= Math.Sign(state.Zoom) * step;
            }
        }

        // A held input sets the speed (the original has no ramp); a released one glides by the momentum factor.
        private static float Drive(float speed, int input, float held, float glide)
        {
            if (input != 0)
            {
                return Math.Sign(input) * held;
            }

            speed *= glide;
            return Math.Abs(speed) < StopUnitsPerSecond ? 0f : speed;
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        private static int Mod(int value, int period)
        {
            int result = value % period;
            return result < 0 ? result + period : result;
        }
    }
}
