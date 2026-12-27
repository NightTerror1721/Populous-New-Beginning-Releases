using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A point of a footprint, in world units from the centre of the building's anchor cell: x east, z north. A smoke point
    /// also carries its fire size (<see cref="Size"/>).
    /// </summary>
    public readonly struct FootprintPoint : IEquatable<FootprintPoint>
    {
        /// <summary>East offset in world units.</summary>
        public readonly int X;

        /// <summary>North offset in world units.</summary>
        public readonly int Z;

        /// <summary>
        /// Fire size of a smoke point in 1/16 of the fire object (<c>SHAPES.DAT</c> point middle byte + 1); 0 when the point
        /// has none.
        /// </summary>
        public readonly int Size;

        /// <summary>A point from its offsets (and a smoke point's fire size).</summary>
        public FootprintPoint(int x, int z, int size = 0)
        {
            X = x;
            Z = z;
            Size = size;
        }

        /// <inheritdoc />
        public bool Equals(FootprintPoint other) => X == other.X && Z == other.Z && Size == other.Size;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is FootprintPoint other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((((X * 397) ^ Z) * 397) ^ Size);

        /// <inheritdoc />
        public override string ToString() => Size == 0 ? "(" + X + ", " + Z + ")" : "(" + X + ", " + Z + ", " + Size + ")";
    }
}
