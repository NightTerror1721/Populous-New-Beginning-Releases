using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// A rectangle of cells (or points) on the wrapped map: an origin and a size of 1 … N per axis. A region may cross
    /// the edge of the map (origin near N, size reaching past it); every cell in it is still visited once. A side that
    /// covers the whole axis is stored with origin 0, so equal regions compare equal. Used to say "what changed" and
    /// "what to recompute" without lists: one region per change batch, grown by <see cref="Union"/>.
    /// </summary>
    public readonly struct CellRegion : IEquatable<CellRegion>
    {
        /// <summary>A region of <paramref name="width"/> × <paramref name="height"/> cells from <paramref name="origin"/>.</summary>
        /// <param name="origin">First cell; wrapped into the map.</param>
        /// <param name="width">Cells along X, 1 … N (larger values are capped at N).</param>
        /// <param name="height">Cells along Z, 1 … N (larger values are capped at N).</param>
        /// <param name="metrics">The map the region lives on.</param>
        /// <exception cref="ArgumentOutOfRangeException">A size below 1.</exception>
        public CellRegion(CellCoord origin, int width, int height, in MapMetrics metrics)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "a region has at least one column");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "a region has at least one row");
            }

            int side = metrics.CellsPerSide;
            Width = width >= side ? side : width;
            Height = height >= side ? side : height;
            int originX = Width == side ? 0 : origin.X & metrics.CellMask;
            int originZ = Height == side ? 0 : origin.Z & metrics.CellMask;
            Origin = new CellCoord(originX, originZ);
        }

        /// <summary>First cell (wrapped, 0 … N − 1 on both axes).</summary>
        public CellCoord Origin { get; }

        /// <summary>Cells along X, 1 … N.</summary>
        public int Width { get; }

        /// <summary>Cells along Z, 1 … N.</summary>
        public int Height { get; }

        /// <summary>Number of cells: <see cref="Width"/> × <see cref="Height"/>.</summary>
        public int Count => Width * Height;

        /// <summary>The whole map.</summary>
        public static CellRegion Whole(in MapMetrics metrics) =>
            new CellRegion(default, metrics.CellsPerSide, metrics.CellsPerSide, metrics);

        /// <summary>The single cell <paramref name="cell"/>.</summary>
        public static CellRegion OfCell(CellCoord cell, in MapMetrics metrics) => new CellRegion(cell, 1, 1, metrics);

        /// <summary>The square of side 2 · <paramref name="radius"/> + 1 centred on <paramref name="centre"/>, capped at the map.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative radius.</exception>
        public static CellRegion Around(CellCoord centre, int radius, in MapMetrics metrics)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "the radius cannot be negative");
            }

            int side = radius >= metrics.CellsPerSide ? metrics.CellsPerSide : (2 * radius) + 1;
            return new CellRegion(new CellCoord(centre.X - radius, centre.Z - radius), side, side, metrics);
        }

        /// <summary>This region grown by <paramref name="margin"/> cells on every side, capped at the whole map.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative margin.</exception>
        public CellRegion Expand(int margin, in MapMetrics metrics)
        {
            if (margin < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(margin), margin, "the margin cannot be negative");
            }

            int side = metrics.CellsPerSide;
            int width = margin >= side ? side : Width + (2 * margin);
            int height = margin >= side ? side : Height + (2 * margin);
            return new CellRegion(new CellCoord(Origin.X - margin, Origin.Z - margin), width, height, metrics);
        }

        /// <summary>
        /// The smallest region that holds this one and <paramref name="other"/>. On each axis the two intervals of the
        /// circle are joined the shorter way round; on a tie the interval starts at this region's origin.
        /// </summary>
        public CellRegion Union(CellRegion other, in MapMetrics metrics)
        {
            JoinAxis(Origin.X, Width, other.Origin.X, other.Width, metrics, out int x, out int width);
            JoinAxis(Origin.Z, Height, other.Origin.Z, other.Height, metrics, out int z, out int height);
            return new CellRegion(new CellCoord(x, z), width, height, metrics);
        }

        /// <summary>True when <paramref name="cell"/> (wrapped) is in the region.</summary>
        public bool Contains(CellCoord cell, in MapMetrics metrics) =>
            ((cell.X - Origin.X) & metrics.CellMask) < Width && ((cell.Z - Origin.Z) & metrics.CellMask) < Height;

        /// <summary>
        /// The <paramref name="index"/>-th cell of the region, row by row from the origin (0 … <see cref="Count"/> − 1),
        /// wrapped into the map. Lets callers walk a region with a plain loop, without an enumerator.
        /// </summary>
        public CellCoord CellAt(int index, in MapMetrics metrics) => new CellCoord(
            (Origin.X + (index % Width)) & metrics.CellMask,
            (Origin.Z + (index / Width)) & metrics.CellMask);

        /// <inheritdoc />
        public bool Equals(CellRegion other) => Origin == other.Origin && Width == other.Width && Height == other.Height;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CellRegion other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Origin.GetHashCode() * 397) ^ (Width * 31) ^ Height);

        /// <summary>"[x, z] w×h" (allocates).</summary>
        public override string ToString() => Origin + " " + Width + "x" + Height;

        /// <summary>Equal origin and size.</summary>
        public static bool operator ==(CellRegion a, CellRegion b) => a.Equals(b);

        /// <summary>Different origin or size.</summary>
        public static bool operator !=(CellRegion a, CellRegion b) => !a.Equals(b);

        // Smallest arc of the circle of N cells holding [a, a + lengthA) and [b, b + lengthB).
        private static void JoinAxis(int a, int lengthA, int b, int lengthB, in MapMetrics metrics, out int start, out int length)
        {
            int mask = metrics.CellMask;
            int fromA = Math.Max(lengthA, ((b - a) & mask) + lengthB);
            int fromB = Math.Max(lengthB, ((a - b) & mask) + lengthA);
            if (fromB < fromA)
            {
                start = b;
                length = fromB;
            }
            else
            {
                start = a;
                length = fromA;
            }
        }
    }
}
