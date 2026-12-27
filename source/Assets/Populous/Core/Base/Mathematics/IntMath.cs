namespace Populous.Core.Mathematics
{
    /// <summary>
    /// Exact integer helpers that the .NET Standard 2.1 profile lacks (there is no <c>BitOperations</c> in Unity).
    /// Stateless; every result is defined for every input, and every overflow wraps as documented.
    /// </summary>
    public static class IntMath
    {
        /// <summary>True when <paramref name="value"/> is 1, 2, 4, 8… (zero and negatives are not).</summary>
        public static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

        /// <summary>Floor of the base-2 logarithm: the index of the highest set bit. 0 returns -1.</summary>
        public static int Log2(uint value)
        {
            if (value == 0)
            {
                return -1;
            }

            int result = 0;
            if ((value & 0xFFFF0000u) != 0)
            {
                value >>= 16;
                result += 16;
            }
            if ((value & 0xFF00u) != 0)
            {
                value >>= 8;
                result += 8;
            }
            if ((value & 0xF0u) != 0)
            {
                value >>= 4;
                result += 4;
            }
            if ((value & 0xCu) != 0)
            {
                value >>= 2;
                result += 2;
            }
            if ((value & 0x2u) != 0)
            {
                result += 1;
            }
            return result;
        }

        /// <summary>Rotates the 32 bits right by <paramref name="count"/> (only its low 5 bits are used).</summary>
        public static uint RotateRight(uint value, int count)
        {
            count &= 31;
            return (value >> count) | (value << ((32 - count) & 31));
        }

        /// <summary>
        /// Floor of the square root, exact to the last bit for every input (including <see cref="ulong.MaxValue"/>).
        /// Classic digit-by-digit method: two bits of input per iteration, at most 32 iterations, no division.
        /// </summary>
        public static uint Sqrt(ulong value)
        {
            ulong remainder = value;
            ulong root = 0;
            ulong bit = 1UL << 62;
            while (bit > remainder)
            {
                bit >>= 2;
            }

            while (bit != 0)
            {
                ulong trial = root + bit;
                if (remainder >= trial)
                {
                    remainder -= trial;
                    root = (root >> 1) + bit;
                }
                else
                {
                    root >>= 1;
                }
                bit >>= 2;
            }
            return (uint)root;
        }

        /// <summary>Floor of the square root of a 32-bit value.</summary>
        public static uint Sqrt(uint value) => Sqrt((ulong)value);

        /// <summary>Absolute value. <see cref="int.MinValue"/> has no positive counterpart and returns itself (wraps).</summary>
        public static int Abs(int value) => unchecked(value < 0 ? -value : value);

        /// <summary>
        /// 1 for true, 0 for false. Use it instead of <c>(flag ? 1 : 0)</c> inside a larger expression: IL2CPP (Unity 6.3)
        /// spills the values already computed in the expression across the branch of a <c>?:</c> with the type of their
        /// first operand, so <c>aByte | (b &lt;&lt; 8) | (flag ? 1 : 0)</c> loses <c>b</c> (plan F18.1 P2). A call has no branch.
        /// </summary>
        public static int Bit(bool value) => value ? 1 : 0;

        /// <summary>-1, 0 or 1.</summary>
        public static int Sign(int value) => unchecked((value >> 31) | (int)((uint)-value >> 31));

        /// <summary><paramref name="value"/> limited to [<paramref name="min"/>, <paramref name="max"/>] (min wins if min > max).</summary>
        public static int Clamp(int value, int min, int max)
        {
            if (value > max)
            {
                value = max;
            }
            return value < min ? min : value;
        }

        /// <summary>
        /// Integer division rounded towards negative infinity (C# <c>/</c> rounds towards zero): -7 / 2 is -4, not -3.
        /// A zero divisor throws <see cref="System.DivideByZeroException"/>; <c>int.MinValue / -1</c> wraps to int.MinValue.
        /// </summary>
        public static int FloorDiv(int a, int b)
        {
            long quotient = (long)a / b;
            if ((long)a % b != 0 && ((a ^ b) < 0))
            {
                quotient--;
            }
            return unchecked((int)quotient);
        }
    }
}
