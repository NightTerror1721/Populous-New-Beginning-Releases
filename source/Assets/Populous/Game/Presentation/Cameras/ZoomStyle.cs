using System;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>How the camera zooms.</summary>
    public enum ZoomStyle
    {
        /// <summary>The original: the view blends towards the zoomed-in and zoomed-out presets, and returns to neutral.</summary>
        Presets = 0,

        /// <summary>Only the eye distance changes, so the angle stays (plan F3.21); the zoom stays where the player left it.</summary>
        Distance = 1,
    }
}
