using System;
using System.Globalization;

namespace Populous.Data.Generation
{
    /// <summary>A position on the generated map in Q16 cells (<see cref="Fx.One"/> = one cell), 0 … side.</summary>
    public readonly struct GenPoint : IEquatable<GenPoint>
    {
        /// <summary>X in Q16 cells.</summary>
        public readonly int X;

        /// <summary>Z in Q16 cells.</summary>
        public readonly int Z;

        /// <summary>A point at (<paramref name="x"/>, <paramref name="z"/>) Q16 cells.</summary>
        public GenPoint(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <summary>The point at the corner of cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static GenPoint OfCell(int x, int z) => new GenPoint(x << 16, z << 16);

        /// <summary>The cell X (rounded to nearest).</summary>
        public int CellX => (X + Fx.Half) >> 16;

        /// <summary>The cell Z (rounded to nearest).</summary>
        public int CellZ => (Z + Fx.Half) >> 16;

        /// <summary>The point wrapped into the map of side <paramref name="side"/>.</summary>
        public GenPoint Wrapped(int side) => new GenPoint(TorusMath.WrapQ(X, side), TorusMath.WrapQ(Z, side));

        /// <inheritdoc/>
        public bool Equals(GenPoint other) => X == other.X && Z == other.Z;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is GenPoint other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => unchecked((X * 397) ^ Z);

        /// <inheritdoc/>
        public override string ToString() =>
            "(" + (X >> 16).ToString(CultureInfo.InvariantCulture) + ", " + (Z >> 16).ToString(CultureInfo.InvariantCulture) + ")";
    }
}
