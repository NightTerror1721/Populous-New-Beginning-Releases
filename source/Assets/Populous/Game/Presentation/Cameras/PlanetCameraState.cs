namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The planet camera's state (plan F3.11, F3.23): where it looks, how it is turned and zoomed, and how fast it is moving.
    /// The pivot is at sea level; positions are world units (512 per cell), the heading is in angle steps (2,048 per turn).
    /// Speeds are per second, as the original's player camera keeps them.
    /// </summary>
    public struct PlanetCameraState
    {
        /// <summary>Pivot X in world units, wrapped into the map.</summary>
        public int FocusX;

        /// <summary>Pivot Z in world units, wrapped into the map.</summary>
        public int FocusZ;

        /// <summary>Heading in angle steps (0 … 2,047).</summary>
        public int Heading;

        /// <summary>Zoom, −8,192 … 8,192 (<see cref="ZoomLevel"/> is the preset value).</summary>
        public int Zoom;

        /// <summary>Tilt in the view presets' steps (1,536 looks straight down, 2,048 straight ahead); used by the distance zoom.</summary>
        public int TiltSteps;

        /// <summary>Forward speed in world units per second.</summary>
        public float ForwardSpeed;

        /// <summary>Sideways speed (positive = right) in world units per second.</summary>
        public float SideSpeed;

        /// <summary>Turn speed in angle steps per second.</summary>
        public float TurnSpeed;

        /// <summary>Zoom speed in zoom units per second.</summary>
        public float ZoomSpeed;

        /// <summary>Tilt speed in steps per second (positive = looking further down).</summary>
        public float TiltSpeed;

        /// <summary>Seconds since the last zoom input (the preset zoom's return to neutral).</summary>
        public float SecondsWithoutZoom;

        // Fractions of a world unit, a step and a zoom unit not applied yet, so slow movement is not lost.
        internal float CarryX;
        internal float CarryZ;
        internal float CarryHeading;
        internal float CarryZoom;
        internal float CarryTilt;

        /// <summary>The zoom as the view presets use it (−1,024 … 1,024).</summary>
        public int ZoomLevel => Zoom >> 3;
    }
}
