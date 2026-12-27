using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>A mouse drag in progress, kept between frames.</summary>
    public struct PlanetCameraDrag
    {
        /// <summary>The drag button is held.</summary>
        public bool Active;

        /// <summary>The drag started in the bottom band, so it turns instead of moving.</summary>
        public bool Turning;
    }
}
