using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>The pixels of one HUD sprite piece, rows top-down (as the original draws), RGBA.</summary>
    public sealed class PiecePixels
    {
        /// <summary>Wraps <paramref name="pixels"/> (top-down rows of <paramref name="width"/>).</summary>
        public PiecePixels(int width, int height, Color32[] pixels)
        {
            if (width <= 0 || height <= 0 || pixels == null || pixels.Length < width * height)
            {
                throw new System.ArgumentException("a piece needs width × height pixels");
            }

            Width = width;
            Height = height;
            Pixels = pixels;
        }

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>Top-down rows.</summary>
        public Color32[] Pixels { get; }
    }
}
