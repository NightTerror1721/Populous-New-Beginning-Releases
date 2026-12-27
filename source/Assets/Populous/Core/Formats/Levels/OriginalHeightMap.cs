using System;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// Heights of an original level: 128 × 128 cells, row-major by Z (index = z × 128 + x), values 0 … 1024.
    /// Decoded data only; our own terrain model is <c>Populous.Data.Levels.TerrainHeights</c>.
    /// </summary>
    public sealed class OriginalHeightMap
    {
        /// <summary>Cells per side.</summary>
        public const int Side = LevelFileLayout.Side;

        private const int Mask = Side - 1;

        private readonly ushort[] _heights;

        /// <summary>Wraps an array of exactly 16,384 heights (not copied).</summary>
        public OriginalHeightMap(ushort[] heights)
        {
            if (heights == null)
            {
                throw new ArgumentNullException(nameof(heights));
            }

            if (heights.Length != Side * Side)
            {
                throw new ArgumentException("an original height map has " + (Side * Side) + " cells, got " + heights.Length, nameof(heights));
            }

            _heights = heights;
            int max = 0;
            for (int i = 0; i < heights.Length; i++)
            {
                if (heights[i] > max)
                {
                    max = heights[i];
                }
            }

            MaxHeight = max;
        }

        /// <summary>Height of a cell; <paramref name="x"/> and <paramref name="z"/> wrap (the map is a torus).</summary>
        public ushort this[int x, int z] => _heights[((z & Mask) * Side) + (x & Mask)];

        /// <summary>All heights, row-major by Z.</summary>
        public ReadOnlySpan<ushort> Values => _heights;

        /// <summary>Highest value in the map.</summary>
        public int MaxHeight { get; }
    }
}
