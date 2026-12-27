using System;

namespace Populous.Core.Spatial
{
    /// <summary>Integer cell coordinates: column X (east) and row Z (north). Wrapped by <see cref="MapMetrics.WrapCell"/>.</summary>
    public readonly struct CellCoord : IEquatable<CellCoord>
    {
        /// <summary>Column.</summary>
        public readonly int X;

        /// <summary>Row.</summary>
        public readonly int Z;

        /// <summary>A cell from its column and row.</summary>
        public CellCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <summary>Same column and row.</summary>
        public static bool operator ==(CellCoord a, CellCoord b) => a.X == b.X && a.Z == b.Z;

        /// <summary>Different column or row.</summary>
        public static bool operator !=(CellCoord a, CellCoord b) => !(a == b);

        /// <inheritdoc />
        public bool Equals(CellCoord other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CellCoord other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(X * 397 ^ Z);

        /// <summary>"[x, z]" (allocates).</summary>
        public override string ToString() => "[" + X + ", " + Z + "]";
    }
}
