using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>One step of a <see cref="SurfaceRecipe"/>: what to draw where (virtual pixels, origin top-left, y down).</summary>
    public readonly struct SurfaceOp
    {
        /// <summary>Builds a step.</summary>
        public SurfaceOp(SurfaceOpKind kind, string name, RectInt rect, Color32 colour)
        {
            Kind = kind;
            Name = name;
            Rect = rect;
            Colour = colour;
        }

        /// <summary>What it draws.</summary>
        public SurfaceOpKind Kind { get; }

        /// <summary>The piece (tile, piece) or the 9-slice's prefix (nine).</summary>
        public string Name { get; }

        /// <summary>Where, in virtual pixels from the surface's top-left.</summary>
        public RectInt Rect { get; }

        /// <summary>The colour of a fill.</summary>
        public Color32 Colour { get; }
    }
}
