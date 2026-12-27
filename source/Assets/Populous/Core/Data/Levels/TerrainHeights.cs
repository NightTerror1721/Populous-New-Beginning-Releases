using System;
using Populous.Core.Spatial;

namespace Populous.Data.Levels
{
    /// <summary>
    /// One square layer of heights, N × N with N ∈ {64, 128, 256} (<see cref="MapSize"/>), row-major by Z
    /// (index = z × N + x). Values 0 … <see cref="MaxHeight"/>. Immutable.
    /// </summary>
    public sealed class TerrainHeights : IEquatable<TerrainHeights>
    {
        /// <summary>Highest height value (the original's maximum).</summary>
        public const int MaxHeight = 1024;

        private readonly ushort[] _values;

        /// <summary>Copies <paramref name="values"/>; their count must be N².</summary>
        /// <exception cref="ArgumentException">Unsupported size, wrong count or a value above <see cref="MaxHeight"/>.</exception>
        public TerrainHeights(MapSize size, ReadOnlySpan<ushort> values)
        {
            int side = (int)size;
            if (!MapMetrics.IsSupported(side))
            {
                throw new ArgumentException("unsupported map size " + side, nameof(size));
            }

            if (values.Length != side * side)
            {
                throw new ArgumentException("a " + side + " map has " + (side * side) + " heights, got " + values.Length, nameof(values));
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] > MaxHeight)
                {
                    throw new ArgumentException("height " + values[i] + " at (" + (i % side) + ", " + (i / side) + ") is above " + MaxHeight, nameof(values));
                }
            }

            Size = size;
            Side = side;
            _values = values.ToArray();
        }

        /// <summary>Map size.</summary>
        public MapSize Size { get; }

        /// <summary>Cells per side.</summary>
        public int Side { get; }

        /// <summary>Height of a cell (no wrapping: 0 … Side − 1).</summary>
        public ushort this[int x, int z]
        {
            get
            {
                if ((uint)x >= (uint)Side || (uint)z >= (uint)Side)
                {
                    throw new ArgumentOutOfRangeException(x < 0 || x >= Side ? nameof(x) : nameof(z));
                }

                return _values[(z * Side) + x];
            }
        }

        /// <summary>All heights, row-major by Z.</summary>
        public ReadOnlySpan<ushort> Values => _values;

        /// <inheritdoc />
        public bool Equals(TerrainHeights other) =>
            other != null && Size == other.Size && Values.SequenceEqual(other.Values);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as TerrainHeights);

        /// <inheritdoc />
        public override int GetHashCode() => (int)Size;
    }
}
