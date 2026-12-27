using Populous.Core.Spatial;
using UnityEngine;

namespace Populous.Presentation.Spells
{
    /// <summary>One dot of the range ring: its ground point, the terrain height there and its sprite frame (0 … 11).</summary>
    public struct RingDot
    {
        /// <summary>The point on the circle (wrapped).</summary>
        public WorldCoord Point;

        /// <summary>The terrain's height under it.</summary>
        public int Height;

        /// <summary>The frame of the dot's 12-frame strip.</summary>
        public int Frame;

        /// <summary>Where the view drew it, cells on the map copy nearest the camera (unset by <see cref="SpellRangeRing.Fill"/>).</summary>
        public Vector2 Cells;
    }
}
