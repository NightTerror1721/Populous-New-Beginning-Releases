using System.Runtime.InteropServices;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>A round mark painted on the globe's surface.</summary>
    public struct GlobeCircle
    {
        /// <summary>Centre, cells.</summary>
        public Vector2 Centre;

        /// <summary>Radius, cells.</summary>
        public float Radius;

        /// <summary>Style.</summary>
        public GlobeCircleStyle Style;

        /// <summary>Colour index (as <see cref="GlobeMarker.Colour"/>; fights use white: −1).</summary>
        public int Colour;
    }
}
