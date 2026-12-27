namespace Populous.Presentation.Cameras
{
    /// <summary>What the player asks of the camera this frame: −1, 0 or +1 per axis, fast mode, a mouse drag and the wheel.</summary>
    public struct PlanetCameraIntent
    {
        /// <summary>+1 forward, −1 back.</summary>
        public int Forward;

        /// <summary>+1 right, −1 left (moving sideways, never turning).</summary>
        public int Side;

        /// <summary>+1 clockwise, −1 anticlockwise.</summary>
        public int Turn;

        /// <summary>+1 in, −1 out.</summary>
        public int Zoom;

        /// <summary>+1 looks further down, −1 towards the horizon (plan F3.25).</summary>
        public int Tilt;

        /// <summary>Move and turn <see cref="PlanetCameraSettings.FastFactor"/> times faster.</summary>
        public bool Fast;

        /// <summary>A mouse drag is held: its amounts below replace the speeds (a still drag holds the camera still).</summary>
        public bool Dragging;

        /// <summary>Angle steps a mouse drag turns this frame.</summary>
        public float DragTurnSteps;

        /// <summary>World units a mouse drag moves forward this frame.</summary>
        public float DragForwardUnits;

        /// <summary>World units a mouse drag moves sideways (positive = right) this frame.</summary>
        public float DragSideUnits;

        /// <summary>Wheel notches this frame, fractions included (positive = in).</summary>
        public float ZoomNotches;

        /// <summary>Ctrl + wheel notches this frame (positive = towards the horizon).</summary>
        public float TiltNotches;
    }
}
