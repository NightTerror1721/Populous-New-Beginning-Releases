using System;

namespace Populous.Core.Mathematics
{
    /// <summary>
    /// 2D fixed-point vector on the ground plane: X (east) and Z (north), like the world. There is no Y because the
    /// simulation's horizontal maths never needs one; heights are handled separately.
    /// Operators wrap on overflow like <see cref="Fixed32"/>; the <c>…Raw</c> members are exact in 64 bits.
    /// </summary>
    public readonly struct FixVec2 : IEquatable<FixVec2>
    {
        /// <summary>East component.</summary>
        public readonly Fixed32 X;

        /// <summary>North component.</summary>
        public readonly Fixed32 Z;

        // Squared lengths up to this (Q32.32) can be shifted left by 32 bits without overflow.
        private const ulong SmallLengthSquaredRaw = (1UL << 31) - 1;

        /// <summary>A vector from its components.</summary>
        public FixVec2(Fixed32 x, Fixed32 z)
        {
            X = x;
            Z = z;
        }

        /// <summary>(0, 0).</summary>
        public static FixVec2 Zero => default;

        /// <summary>(1, 0): east.</summary>
        public static FixVec2 UnitX => new FixVec2(Fixed32.One, Fixed32.Zero);

        /// <summary>(0, 1): north.</summary>
        public static FixVec2 UnitZ => new FixVec2(Fixed32.Zero, Fixed32.One);

        /// <summary>Component-wise sum.</summary>
        public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new FixVec2(a.X + b.X, a.Z + b.Z);

        /// <summary>Component-wise difference.</summary>
        public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new FixVec2(a.X - b.X, a.Z - b.Z);

        /// <summary>Opposite vector.</summary>
        public static FixVec2 operator -(FixVec2 v) => new FixVec2(-v.X, -v.Z);

        /// <summary>Scaled by a fixed-point factor.</summary>
        public static FixVec2 operator *(FixVec2 v, Fixed32 s) => new FixVec2(v.X * s, v.Z * s);

        /// <summary>Scaled by a fixed-point factor.</summary>
        public static FixVec2 operator *(Fixed32 s, FixVec2 v) => new FixVec2(v.X * s, v.Z * s);

        /// <summary>Scaled by an integer factor.</summary>
        public static FixVec2 operator *(FixVec2 v, int s) => new FixVec2(v.X * s, v.Z * s);

        /// <summary>Divided by a fixed-point divisor (zero throws).</summary>
        public static FixVec2 operator /(FixVec2 v, Fixed32 s) => new FixVec2(v.X / s, v.Z / s);

        /// <summary>Component-wise equality.</summary>
        public static bool operator ==(FixVec2 a, FixVec2 b) => a.X == b.X && a.Z == b.Z;

        /// <summary>Component-wise inequality.</summary>
        public static bool operator !=(FixVec2 a, FixVec2 b) => !(a == b);

        /// <summary>Dot product in <see cref="Fixed32"/>. Wraps when the result exceeds ±32,767 (|components| above ~128); see <see cref="DotRaw"/>.</summary>
        public static Fixed32 Dot(FixVec2 a, FixVec2 b) => a.X * b.X + a.Z * b.Z;

        /// <summary>Exact dot product in Q32.32 (raw × raw summed in 64 bits; only both components at MinValue can wrap).</summary>
        public static long DotRaw(FixVec2 a, FixVec2 b) => (long)a.X.Raw * b.X.Raw + (long)a.Z.Raw * b.Z.Raw;

        /// <summary>
        /// 2D cross product a.X·b.Z − a.Z·b.X. Positive when <paramref name="b"/> is counter-clockwise from
        /// <paramref name="a"/> seen from above (a left turn), negative for a right turn, zero when parallel.
        /// </summary>
        public static Fixed32 Cross(FixVec2 a, FixVec2 b) => a.X * b.Z - a.Z * b.X;

        /// <summary>Exact squared length in Q32.32, computed in unsigned 64 bits: never overflows (at most 2^63).</summary>
        public ulong LengthSquaredRaw()
        {
            long x = X.Raw;
            long z = Z.Raw;
            return (ulong)(x * x) + (ulong)(z * z);
        }

        /// <summary>Exact length as an unsigned Q16.16 raw value, floor-rounded. Valid for every vector (≤ 2^31 · √2).</summary>
        public uint LengthRaw() => IntMath.Sqrt(LengthSquaredRaw());

        /// <summary>
        /// Length, floor-rounded to the last bit. A vector longer than <see cref="Fixed32.MaxValue"/> (only possible
        /// with components near ±32,767) returns <see cref="Fixed32.MaxValue"/> instead of wrapping to a negative length;
        /// use <see cref="LengthRaw"/> to get the exact value.
        /// </summary>
        public Fixed32 Length()
        {
            uint length = LengthRaw();
            return length > int.MaxValue ? Fixed32.MaxValue : Fixed32.FromRaw((int)length);
        }

        /// <summary>Unit vector in the same direction (length 1 within 2/65,536). Zero stays Zero (never throws).</summary>
        public FixVec2 Normalized()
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
            return new FixVec2(
                Fixed32.FromRaw((int)(((long)X.Raw << shift) / divisor)),
                Fixed32.FromRaw((int)(((long)Z.Raw << shift) / divisor)));
        }

        /// <summary>Same direction, length limited to <paramref name="maxLength"/>; a non-positive maximum gives Zero.</summary>
        public FixVec2 ClampLength(Fixed32 maxLength)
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
            return new FixVec2(
                Fixed32.FromRaw((int)(X.Raw * max / length)),
                Fixed32.FromRaw((int)(Z.Raw * max / length)));
        }

        /// <inheritdoc />
        public bool Equals(FixVec2 other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is FixVec2 other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(X.Raw * 397 ^ Z.Raw);

        /// <summary>"(x, z)" with decimals (allocates).</summary>
        public override string ToString() => "(" + X + ", " + Z + ")";
    }
}
