using System;

namespace Populous.Core.Mathematics
{
    /// <summary>
    /// 3D fixed-point vector: X east, Y up, Z north. Used for effects and projectiles with height.
    /// Operators wrap on overflow like <see cref="Fixed32"/>; the <c>…Raw</c> members are exact in 64 bits.
    /// </summary>
    public readonly struct FixVec3 : IEquatable<FixVec3>
    {
        /// <summary>East component.</summary>
        public readonly Fixed32 X;

        /// <summary>Up component.</summary>
        public readonly Fixed32 Y;

        /// <summary>North component.</summary>
        public readonly Fixed32 Z;

        // Squared lengths up to this (Q32.32) can be shifted left by 32 bits without overflow.
        private const ulong SmallLengthSquaredRaw = (1UL << 31) - 1;

        /// <summary>A vector from its components.</summary>
        public FixVec3(Fixed32 x, Fixed32 y, Fixed32 z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>(0, 0, 0).</summary>
        public static FixVec3 Zero => default;

        /// <summary>(1, 0, 0): east.</summary>
        public static FixVec3 UnitX => new FixVec3(Fixed32.One, Fixed32.Zero, Fixed32.Zero);

        /// <summary>(0, 1, 0): up.</summary>
        public static FixVec3 UnitY => new FixVec3(Fixed32.Zero, Fixed32.One, Fixed32.Zero);

        /// <summary>(0, 0, 1): north.</summary>
        public static FixVec3 UnitZ => new FixVec3(Fixed32.Zero, Fixed32.Zero, Fixed32.One);

        /// <summary>The projection on the ground plane (X, Z).</summary>
        public FixVec2 Ground => new FixVec2(X, Z);

        /// <summary>Component-wise sum.</summary>
        public static FixVec3 operator +(FixVec3 a, FixVec3 b) => new FixVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        /// <summary>Component-wise difference.</summary>
        public static FixVec3 operator -(FixVec3 a, FixVec3 b) => new FixVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        /// <summary>Opposite vector.</summary>
        public static FixVec3 operator -(FixVec3 v) => new FixVec3(-v.X, -v.Y, -v.Z);

        /// <summary>Scaled by a fixed-point factor.</summary>
        public static FixVec3 operator *(FixVec3 v, Fixed32 s) => new FixVec3(v.X * s, v.Y * s, v.Z * s);

        /// <summary>Scaled by a fixed-point factor.</summary>
        public static FixVec3 operator *(Fixed32 s, FixVec3 v) => new FixVec3(v.X * s, v.Y * s, v.Z * s);

        /// <summary>Scaled by an integer factor.</summary>
        public static FixVec3 operator *(FixVec3 v, int s) => new FixVec3(v.X * s, v.Y * s, v.Z * s);

        /// <summary>Divided by a fixed-point divisor (zero throws).</summary>
        public static FixVec3 operator /(FixVec3 v, Fixed32 s) => new FixVec3(v.X / s, v.Y / s, v.Z / s);

        /// <summary>Component-wise equality.</summary>
        public static bool operator ==(FixVec3 a, FixVec3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;

        /// <summary>Component-wise inequality.</summary>
        public static bool operator !=(FixVec3 a, FixVec3 b) => !(a == b);

        /// <summary>Dot product in <see cref="Fixed32"/>; wraps for large vectors, see <see cref="DotRaw"/>.</summary>
        public static Fixed32 Dot(FixVec3 a, FixVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>
        /// Dot product in Q32.32, summed in 64 bits. Exact while the sum of the three |products| stays below 2^63: it can
        /// wrap only when all components are above ~26,755 in magnitude (or two pairs sit at MinValue).
        /// </summary>
        public static long DotRaw(FixVec3 a, FixVec3 b) =>
            (long)a.X.Raw * b.X.Raw + (long)a.Y.Raw * b.Y.Raw + (long)a.Z.Raw * b.Z.Raw;

        /// <summary>Cross product (right-handed in X, Y, Z order); wraps for large vectors.</summary>
        public static FixVec3 Cross(FixVec3 a, FixVec3 b) => new FixVec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

        /// <summary>Exact squared length in Q32.32: three squares of at most 2^62 each, summed in unsigned 64 bits.</summary>
        public ulong LengthSquaredRaw()
        {
            long x = X.Raw;
            long y = Y.Raw;
            long z = Z.Raw;
            return (ulong)(x * x) + (ulong)(y * y) + (ulong)(z * z);
        }

        /// <summary>Exact length as an unsigned Q16.16 raw value, floor-rounded. Valid for every vector.</summary>
        public uint LengthRaw() => IntMath.Sqrt(LengthSquaredRaw());

        /// <summary>Length, floor-rounded; saturates at <see cref="Fixed32.MaxValue"/> instead of wrapping (see <see cref="LengthRaw"/>).</summary>
        public Fixed32 Length()
        {
            uint length = LengthRaw();
            return length > int.MaxValue ? Fixed32.MaxValue : Fixed32.FromRaw((int)length);
        }

        /// <summary>Unit vector in the same direction. Zero stays Zero (never throws).</summary>
        public FixVec3 Normalized()
        {
            ulong lengthSquared = LengthSquaredRaw();
            if (lengthSquared == 0)
            {
                return Zero;
            }

            // Short vectors (length below ~0.7) lose precision in a Q16.16 length, so their length is taken with
            // 16 extra fractional bits and the components are shifted by 32 instead of 16.
            int shift = Fixed32.FractionBits;
            ulong length = IntMath.Sqrt(lengthSquared);
            if (lengthSquared <= SmallLengthSquaredRaw)
            {
                shift += Fixed32.FractionBits;
                length = IntMath.Sqrt(lengthSquared << (2 * Fixed32.FractionBits));
            }
            long divisor = (long)length;
            return new FixVec3(
                Fixed32.FromRaw((int)(((long)X.Raw << shift) / divisor)),
                Fixed32.FromRaw((int)(((long)Y.Raw << shift) / divisor)),
                Fixed32.FromRaw((int)(((long)Z.Raw << shift) / divisor)));
        }

        /// <summary>Same direction, length limited to <paramref name="maxLength"/>; a non-positive maximum gives Zero.</summary>
        public FixVec3 ClampLength(Fixed32 maxLength)
        {
            if (maxLength.Raw <= 0)
            {
                return Zero;
            }

            long max = maxLength.Raw;
            if (LengthSquaredRaw() <= (ulong)(max * max))
            {
                return this;
            }

            uint length = LengthRaw();
            return new FixVec3(
                Fixed32.FromRaw((int)(X.Raw * max / length)),
                Fixed32.FromRaw((int)(Y.Raw * max / length)),
                Fixed32.FromRaw((int)(Z.Raw * max / length)));
        }

        /// <inheritdoc />
        public bool Equals(FixVec3 other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is FixVec3 other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((X.Raw * 397 ^ Y.Raw) * 397 ^ Z.Raw);

        /// <summary>"(x, y, z)" with decimals (allocates).</summary>
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
