using System;
using System.Globalization;

namespace Populous.Core.Mathematics
{
    /// <summary>
    /// Signed Q16.16 fixed-point number: the value is <see cref="Raw"/> / 65,536.
    /// Range [-32,768, 32,767.99998], step 1/65,536 (≈ 0.0000153).
    /// <para>
    /// Arithmetic is integer only and therefore deterministic on every CPU and runtime.
    /// Overflow wraps (two's complement) and is not detected: <c>MaxValue + Epsilon == MinValue</c>.
    /// Multiplication rounds towards negative infinity (an arithmetic shift, like the original's <c>&gt;&gt; 16</c>);
    /// division truncates towards zero (C# <c>/</c>). Use <see cref="MulDiv"/> when an intermediate product is large.
    /// </para>
    /// </summary>
    public readonly struct Fixed32 : IEquatable<Fixed32>, IComparable<Fixed32>
    {
        /// <summary>Number of fractional bits.</summary>
        public const int FractionBits = 16;

        /// <summary>Raw value of 1.0 (65,536).</summary>
        public const int OneRaw = 1 << FractionBits;

        /// <summary>Mask of the fractional bits.</summary>
        public const int FractionMask = OneRaw - 1;

        private const int HalfRaw = OneRaw / 2;

        /// <summary>The value multiplied by 65,536.</summary>
        public readonly int Raw;

        private Fixed32(int raw)
        {
            Raw = raw;
        }

        /// <summary>0.</summary>
        public static Fixed32 Zero => default;

        /// <summary>1.</summary>
        public static Fixed32 One => new Fixed32(OneRaw);

        /// <summary>0.5.</summary>
        public static Fixed32 Half => new Fixed32(HalfRaw);

        /// <summary>-32,768.</summary>
        public static Fixed32 MinValue => new Fixed32(int.MinValue);

        /// <summary>32,767.99998.</summary>
        public static Fixed32 MaxValue => new Fixed32(int.MaxValue);

        /// <summary>The smallest positive value, 1/65,536.</summary>
        public static Fixed32 Epsilon => new Fixed32(1);

        // ── Construction ────────────────────────────────────────────────────────────────

        /// <summary>The number whose raw representation is <paramref name="raw"/>.</summary>
        public static Fixed32 FromRaw(int raw) => new Fixed32(raw);

        /// <summary>An integer; wraps outside [-32,768, 32,767].</summary>
        public static Fixed32 FromInt(int value) => new Fixed32(unchecked(value << FractionBits));

        /// <summary>
        /// <paramref name="numerator"/> / <paramref name="denominator"/>, rounded to the nearest step, ties away from zero.
        /// Meant for data and constants (for example 56/32). A zero denominator throws
        /// <see cref="DivideByZeroException"/> (a data error found at load time, never inside a tick).
        /// </summary>
        public static Fixed32 FromFraction(int numerator, int denominator)
        {
            if (denominator == 0)
            {
                throw new DivideByZeroException("Fixed32.FromFraction: the denominator is zero.");
            }

            long scaled = (long)numerator << FractionBits;
            long quotient = scaled / denominator;
            long remainder = scaled % denominator;
            long absRemainder = remainder < 0 ? -remainder : remainder;
            long absDenominator = denominator < 0 ? -(long)denominator : denominator;
            if (absRemainder * 2 >= absDenominator)
            {
                quotient += (scaled < 0) == (denominator < 0) ? 1 : -1;
            }
            return new Fixed32(unchecked((int)quotient));
        }

        // ── Conversion ──────────────────────────────────────────────────────────────────

        /// <summary>Largest integer ≤ this (rounds towards negative infinity).</summary>
        public int FloorToInt() => Raw >> FractionBits;

        /// <summary>Smallest integer ≥ this.</summary>
        public int CeilToInt() => (int)(((long)Raw + FractionMask) >> FractionBits);

        /// <summary>Nearest integer, ties away from zero (2.5 → 3, -2.5 → -3).</summary>
        public int RoundToInt()
        {
            return Raw >= 0
                ? (int)(((long)Raw + HalfRaw) >> FractionBits)
                : -(int)((-(long)Raw + HalfRaw) >> FractionBits);
        }

        /// <summary>Integer part, rounding towards zero (-1.5 → -1).</summary>
        public int TruncateToInt() => Raw >= 0 ? Raw >> FractionBits : -(int)(-(long)Raw >> FractionBits);

        /// <summary>This minus its floor: always in [0, 1), also for negative numbers (-1.25 → 0.75).</summary>
        public Fixed32 Fraction() => new Fixed32(Raw & FractionMask);

        // ── Arithmetic (wraps on overflow) ──────────────────────────────────────────────

        /// <summary>Sum; wraps on overflow.</summary>
        public static Fixed32 operator +(Fixed32 a, Fixed32 b) => new Fixed32(unchecked(a.Raw + b.Raw));

        /// <summary>Difference; wraps on overflow.</summary>
        public static Fixed32 operator -(Fixed32 a, Fixed32 b) => new Fixed32(unchecked(a.Raw - b.Raw));

        /// <summary>Negation; <see cref="MinValue"/> stays <see cref="MinValue"/>.</summary>
        public static Fixed32 operator -(Fixed32 a) => new Fixed32(unchecked(-a.Raw));

        /// <summary>Product through a 64-bit intermediate, rounded towards negative infinity; the result wraps.</summary>
        public static Fixed32 operator *(Fixed32 a, Fixed32 b) =>
            new Fixed32(unchecked((int)(((long)a.Raw * b.Raw) >> FractionBits)));

        /// <summary>Product with an integer (exact, wraps on overflow).</summary>
        public static Fixed32 operator *(Fixed32 a, int b) => new Fixed32(unchecked(a.Raw * b));

        /// <summary>Product with an integer (exact, wraps on overflow).</summary>
        public static Fixed32 operator *(int a, Fixed32 b) => new Fixed32(unchecked(a * b.Raw));

        /// <summary>
        /// Quotient through a 64-bit intermediate, truncated towards zero; the result wraps.
        /// A zero divisor throws <see cref="DivideByZeroException"/> (a programming error: check before dividing).
        /// </summary>
        public static Fixed32 operator /(Fixed32 a, Fixed32 b) =>
            new Fixed32(unchecked((int)(((long)a.Raw << FractionBits) / b.Raw)));

        /// <summary>Quotient by an integer, truncated towards zero. A zero divisor throws.</summary>
        public static Fixed32 operator /(Fixed32 a, int b) => new Fixed32(unchecked((int)((long)a.Raw / b)));

        /// <summary>Remainder with the sign of the dividend (like C# <c>%</c>). A zero divisor throws.</summary>
        public static Fixed32 operator %(Fixed32 a, Fixed32 b) => new Fixed32(unchecked((int)((long)a.Raw % b.Raw)));

        /// <summary>
        /// Divides by 2^<paramref name="shift"/>, rounding towards negative infinity. <paramref name="shift"/> must be in
        /// 0…31: like every C# shift, only its low 5 bits are used (a shift of 32 does nothing).
        /// </summary>
        public static Fixed32 operator >>(Fixed32 a, int shift) => new Fixed32(a.Raw >> shift);

        /// <summary>Multiplies by 2^<paramref name="shift"/>; wraps on overflow. <paramref name="shift"/> must be in 0…31 (low 5 bits used).</summary>
        public static Fixed32 operator <<(Fixed32 a, int shift) => new Fixed32(unchecked(a.Raw << shift));

        /// <summary>
        /// <paramref name="a"/> × <paramref name="b"/> / <paramref name="c"/> with a 64-bit intermediate, so the
        /// product never overflows in the middle step (30,000 × 30,000 / 30,000 is 30,000). Truncates towards zero;
        /// the final result wraps; a zero <paramref name="c"/> throws.
        /// </summary>
        public static Fixed32 MulDiv(Fixed32 a, Fixed32 b, Fixed32 c) =>
            new Fixed32(unchecked((int)((long)a.Raw * b.Raw / c.Raw)));

        // ── Comparison and equality ─────────────────────────────────────────────────────

        /// <summary>Equality of the raw values.</summary>
        public static bool operator ==(Fixed32 a, Fixed32 b) => a.Raw == b.Raw;

        /// <summary>Inequality of the raw values.</summary>
        public static bool operator !=(Fixed32 a, Fixed32 b) => a.Raw != b.Raw;

        /// <summary>Less than.</summary>
        public static bool operator <(Fixed32 a, Fixed32 b) => a.Raw < b.Raw;

        /// <summary>Greater than.</summary>
        public static bool operator >(Fixed32 a, Fixed32 b) => a.Raw > b.Raw;

        /// <summary>Less than or equal.</summary>
        public static bool operator <=(Fixed32 a, Fixed32 b) => a.Raw <= b.Raw;

        /// <summary>Greater than or equal.</summary>
        public static bool operator >=(Fixed32 a, Fixed32 b) => a.Raw >= b.Raw;

        /// <inheritdoc />
        public bool Equals(Fixed32 other) => Raw == other.Raw;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is Fixed32 other && Raw == other.Raw;

        /// <inheritdoc />
        public override int GetHashCode() => Raw;

        /// <inheritdoc />
        public int CompareTo(Fixed32 other) => Raw.CompareTo(other.Raw);

        // ── Functions ───────────────────────────────────────────────────────────────────

        /// <summary>Absolute value; <see cref="MinValue"/> stays <see cref="MinValue"/> (wraps).</summary>
        public static Fixed32 Abs(Fixed32 value) => new Fixed32(IntMath.Abs(value.Raw));

        /// <summary>-1, 0 or 1.</summary>
        public static int Sign(Fixed32 value) => IntMath.Sign(value.Raw);

        /// <summary>The smaller of the two.</summary>
        public static Fixed32 Min(Fixed32 a, Fixed32 b) => a.Raw <= b.Raw ? a : b;

        /// <summary>The larger of the two.</summary>
        public static Fixed32 Max(Fixed32 a, Fixed32 b) => a.Raw >= b.Raw ? a : b;

        /// <summary><paramref name="value"/> limited to [<paramref name="min"/>, <paramref name="max"/>].</summary>
        public static Fixed32 Clamp(Fixed32 value, Fixed32 min, Fixed32 max) =>
            new Fixed32(IntMath.Clamp(value.Raw, min.Raw, max.Raw));

        /// <summary>Largest whole number ≤ value.</summary>
        public static Fixed32 Floor(Fixed32 value) => new Fixed32(value.Raw & ~FractionMask);

        /// <summary>Smallest whole number ≥ value; wraps above 32,767.</summary>
        public static Fixed32 Ceiling(Fixed32 value) =>
            new Fixed32(unchecked((int)(((long)value.Raw + FractionMask) & ~(long)FractionMask)));

        /// <summary>
        /// <paramref name="a"/> + (<paramref name="b"/> − <paramref name="a"/>) × <paramref name="t"/>, t not clamped.
        /// The difference is taken in 64 bits, so Lerp(-20,000, 20,000, t) works; only a result outside the range wraps.
        /// </summary>
        public static Fixed32 Lerp(Fixed32 a, Fixed32 b, Fixed32 t) =>
            new Fixed32(unchecked(a.Raw + (int)((((long)b.Raw - a.Raw) * t.Raw) >> FractionBits)));

        /// <summary>Floor of the square root, exact to the last bit. Negative input returns <see cref="Zero"/>.</summary>
        public static Fixed32 Sqrt(Fixed32 value)
        {
            if (value.Raw <= 0)
            {
                return Zero;
            }
            // sqrt(Raw / 2^16) × 2^16 = sqrt(Raw × 2^16).
            return new Fixed32((int)IntMath.Sqrt((ulong)value.Raw << FractionBits));
        }

        // ── Text ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Decimal text with up to five decimals, truncated, invariant culture ("1.5", "-0.25", "32767.99998").
        /// Built with integers only. For logs and tests: it allocates.
        /// </summary>
        public override string ToString()
        {
            long magnitude = Raw < 0 ? -(long)Raw : Raw;
            long whole = magnitude >> FractionBits;
            long decimals = ((magnitude & FractionMask) * 100000) >> FractionBits;

            string sign = Raw < 0 ? "-" : "";
            string wholeText = whole.ToString(CultureInfo.InvariantCulture);
            if (decimals == 0)
            {
                return sign + wholeText;
            }

            string decimalText = decimals.ToString("D5", CultureInfo.InvariantCulture).TrimEnd('0');
            return sign + wholeText + "." + decimalText;
        }
    }
}
