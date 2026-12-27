using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>One frame of the World View's input, filled by the Input layer from its <c>Globe</c> map (no device reads here).</summary>
    public struct GlobeInputSnapshot
    {
        /// <summary>True on the frame "leave" (Esc) was pressed.</summary>
        public bool Leave;

        /// <summary>The spin keys (arrows / WASD): x right, y up, each −1 … 1.</summary>
        public Vector2 Spin;

        /// <summary>True when there is a pointer device.</summary>
        public bool HasPointer;

        /// <summary>The pointer in screen pixels.</summary>
        public Vector2 Pointer;

        /// <summary>True on the frame the grab button (left) went down.</summary>
        public bool GrabPressed;

        /// <summary>True while the grab button is held.</summary>
        public bool GrabHeld;

        /// <summary>The wheel this frame (sign: + away from the user).</summary>
        public float Wheel;

        /// <summary>True on the frame the pick button (right) went down.</summary>
        public bool PickPressed;
    }
}
