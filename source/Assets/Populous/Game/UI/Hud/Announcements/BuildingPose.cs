using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>The building model's pose: screen scale, spin, pitch and centre.</summary>
    public struct BuildingPose
    {
        /// <summary>Pixels per 256 model units (8 → 40).</summary>
        public float Distance;

        /// <summary>Spin about the vertical, 0 … 2,047.</summary>
        public float Spin;

        /// <summary>Pitch, 0x600 (from above) → 0x7a4 (almost side on).</summary>
        public float Pitch;

        /// <summary>Centre on screen (virtual px).</summary>
        public Vector2 Position;

        /// <summary>Drawn whole, else face by face.</summary>
        public bool Whole;
    }
}
