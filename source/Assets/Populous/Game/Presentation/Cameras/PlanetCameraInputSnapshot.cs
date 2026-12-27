using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>The keyboard and mouse as <see cref="PlanetCameraInput.Build"/> reads them (screen y grows upwards).</summary>
    public struct PlanetCameraInputSnapshot
    {
        /// <summary>Keys held: the arrows, Ctrl, Shift, the zoom keys and the tilt keys.</summary>
        public bool Up, Down, Left, Right, Ctrl, Shift, ZoomIn, ZoomOut, TiltUp, TiltDown, StrafeLeft, StrafeRight;

        /// <summary>A mouse is connected.</summary>
        public bool HasPointer;

        /// <summary>The pointer in screen pixels, from the bottom left.</summary>
        public Vector2 Pointer;

        /// <summary>The pointer's movement this frame, in pixels.</summary>
        public Vector2 PointerDelta;

        /// <summary>The drag button (middle) is held.</summary>
        public bool DragButton;

        /// <summary>Wheel movement this frame in notches, fractions included (positive = away from the player).</summary>
        public float Wheel;

        /// <summary>The screen size in pixels.</summary>
        public int ScreenWidth, ScreenHeight;

        /// <summary>The window has focus (the mouse is ignored otherwise).</summary>
        public bool Focused;
    }
}
