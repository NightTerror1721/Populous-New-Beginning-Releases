using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Q16.16 fixed-point helpers of the map generator (65,536 = 1.0). Integer only, so every machine builds the same
    /// map from the same seed. Powers, logarithms and the gaussian are exact integer algorithms, not tables.
    /// </summary>
    public static class Fx
    {
        /// <summary>1.0.</summary>
        public const int One = 1 << 16;

        /// <summary>0.5.</summary>
        public const int Half = One / 2;

        /// <summary>log2(e).</summary>
        public const int Log2E = 94548;

        // 2^(2^-i) in Q2.30 for i = 1 … 16: the bits of a fraction f give 2^f as a product.
        private static readonly int[] Exp2Bits =
        {
            1518500250, 1276901417, 1170923762, 1121280436, 1097253708, 1085434106, 1079572136, 1076653033,
            1075196443, 1074468888, 1074105294, 1073923544, 1073832680, 1073787251, 1073764537, 1073753181,
        };

        /// <summary><paramref name="value"/> / 100 in Q16 (a percentage or a two-decimal constant: 45 → 0.45).</summary>
        public static int Hundredths(int value) => (int)(((long)value << 16) / 100);

        /// <summary><paramref name="value"/> / 1000 in Q16 (a three-decimal constant: 35 → 0.035).</summary>
        public static int Thousandths(int value) => (int)(((long)value << 16) / 1000);

        /// <summary>a × b.</summary>
        public static int Mul(int a, int b) => (int)(((long)a * b) >> 16);

        /// <summary>a / b (0 when b is 0).</summary>
        public static int Div(int a, int b) => b == 0 ? 0 : (int)(((long)a << 16) / b);

        /// <summary><paramref name="value"/> clamped to <paramref name="min"/> … <paramref name="max"/>.</summary>
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

        /// <summary><paramref name="value"/> clamped to 0 … 1.</summary>
        public static int Clamp01(int value) => Clamp(value, 0, One);

        /// <summary>a + (b − a)·t.</summary>
        public static int Lerp(int a, int b, int t) => a + Mul(b - a, t);

        /// <summary>The cubic smooth step t²(3 − 2t) of t in 0 … 1.</summary>
        public static int Smooth(int t) => Mul(Mul(t, t), (3 * One) - (2 * t));

        /// <summary>
        /// GLSL smoothstep: 0 at <paramref name="edge0"/>, 1 at <paramref name="edge1"/>, smooth in between; the edges may
        /// be in either order (a falling step when <paramref name="edge0"/> &gt; <paramref name="edge1"/>).
        /// </summary>
        public static int SmoothStep(int edge0, int edge1, int value)
        {
            if (edge0 == edge1)
            {
                return value < edge0 ? 0 : One;
            }

            return Smooth(Clamp01(Div(value - edge0, edge1 - edge0)));
        }

        /// <summary>√v of a Q16 value (≥ 0).</summary>
        public static int Sqrt(int value) => value <= 0 ? 0 : (int)IntMath.Sqrt((ulong)value << 16);

        /// <summary>√(dx² + dz²) of Q16 offsets (each at most 2^25, a 512-cell side).</summary>
        public static int Hypot(long dx, long dz) => (int)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));

        /// <summary>log2 of a positive Q16 value, in Q16 (bit-by-bit by repeated squaring).</summary>
        public static int Log2(int value)
        {
            if (value <= 0)
            {
                return -32 * One;
            }

            int msb = IntMath.Log2((uint)value);
            int result = (msb - 16) << 16;

            // Normalise to [1, 2) in Q2.30 and pull 16 fraction bits.
            long y = msb >= 30 ? (long)value >> (msb - 30) : (long)value << (30 - msb);
            for (int bit = 1 << 15; bit > 0; bit >>= 1)
            {
                y = (y * y) >> 30;
                if (y >= 1L << 31)
                {
                    y >>= 1;
                    result += bit;
                }
            }

            return result;
        }

        /// <summary>2^y of a Q16 exponent, in Q16 (0 under 2^-16; saturates at 2^14).</summary>
        public static int Exp2(int exponent)
        {
            if (exponent >= 14 * One)
            {
                return int.MaxValue;
            }

            int whole = exponent >> 16; // floor, also for negatives
            int fraction = exponent & 0xFFFF;
            long r = 1L << 30;
            for (int i = 0; i < 16; i++)
            {
                if ((fraction & (1 << (15 - i))) != 0)
                {
                    r = (r * Exp2Bits[i]) >> 30;
                }
            }

            int shift = 14 - whole; // r is Q30; Q16 · 2^whole = r >> (14 − whole)
            if (shift >= 62)
            {
                return 0;
            }

            return shift >= 0 ? (int)(r >> shift) : (int)(r << -shift);
        }

        /// <summary>x^p for x ≥ 0 and p &gt; 0 (both Q16).</summary>
        public static int Pow(int x, int p) => x <= 0 ? 0 : Exp2(Mul(Log2(x), p));

        /// <summary>e^(−t²) of a Q16 t.</summary>
        public static int Gauss(int t)
        {
            long t2 = ((long)t * t) >> 16;
            if (t2 > 40 * One)
            {
                return 0;
            }

            return Exp2(-Mul((int)t2, Log2E));
        }

        /// <summary>min(2.2, √k): restores the amplitude of a noise averaged over k symmetric copies.</summary>
        public static int SymmetryGain(int copies)
        {
            switch (copies)
            {
                case 1: return One;
                case 2: return 92682;
                case 3: return 113512;
                case 4: return 131072;
                default: return 144179;
            }
        }

        /// <summary>The fractional part of a Q16 value (0 … 1, also for negatives).</summary>
        public static int Frac(int value) => value & 0xFFFF;
    }
}
