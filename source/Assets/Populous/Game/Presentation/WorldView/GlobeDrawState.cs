using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.WorldView
{
    /// <summary>What <see cref="GlobeRenderer.Draw"/> shows this frame.</summary>
    public struct GlobeDrawState
    {
        /// <summary>The cell at the front (cells).</summary>
        public Vector2 Centre;

        /// <summary>Map side, cells.</summary>
        public float Side;

        /// <summary>Globe radius, pixels.</summary>
        public float Radius;

        /// <summary>0 flat map … 1 sphere.</summary>
        public float Bend;

        /// <summary>Pixels per cell of the flat map.</summary>
        public float FlatPixelsPerCell;

        /// <summary>Drawn disc, cells from the centre.</summary>
        public float DiscCells;

        /// <summary>The lit modern globe (relief, sun, sea glint, clouds, air) or the classic flat disc.</summary>
        public bool Lit;

        /// <summary>Cloud cover 0 … 1 (lit only).</summary>
        public float Clouds;

        /// <summary>The globe over the 3D view, 0 … 1.</summary>
        public float GlobeAlpha;

        /// <summary>The black of space, 0 … 1.</summary>
        public float Space;

        /// <summary>Stars, air, sun and markers, 0 … 1.</summary>
        public float Effects;

        /// <summary>Seconds (animations).</summary>
        public float Time;

        /// <summary>Pixels the surface moved since entering (the stars' parallax).</summary>
        public Vector2 StarShift;

        /// <summary>The hovered cell, or (−1, −1).</summary>
        public Vector2Int Hover;

        /// <summary>The hovered cell's glow.</summary>
        public Color HoverColour;

        /// <summary>Marker size factor (1 at 480 pixels high).</summary>
        public float MarkerScale;

        /// <summary>Space lies behind the 3D view (the terrain and things cover it) rather than over it.</summary>
        public bool SpaceBehind;
    }
}
