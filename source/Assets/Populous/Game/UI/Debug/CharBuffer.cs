using System;

namespace Populous.UI.Debug
{
    /// <summary>
    /// A fixed <c>char[]</c> that text is appended to without allocating (plan F4.8): strings, characters, integers,
    /// fixed-point decimals and 8-digit hexadecimal. What does not fit is cut. Handed to TextMeshPro with
    /// <c>SetCharArray(Chars, 0, Length)</c>.
    /// </summary>
    public sealed class CharBuffer
    {
        private readonly char[] _chars;

        /// <summary>A buffer of <paramref name="capacity"/> characters.</summary>
        public CharBuffer(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "at least one character");
            }

            _chars = new char[capacity];
        }

        /// <summary>The characters; only the first <see cref="Length"/> are the text.</summary>
        public char[] Chars => _chars;

        /// <summary>Characters written.</summary>
        public int Length { get; private set; }

        /// <summary>Capacity.</summary>
        public int Capacity => _chars.Length;

        /// <summary>Empties the buffer.</summary>
        public CharBuffer Clear()
        {
            Length = 0;
            return this;
        }

        /// <summary>Appends one character.</summary>
        public CharBuffer Append(char value)
        {
            if (Length < _chars.Length)
            {
                _chars[Length++] = value;
            }

            return this;
        }

        /// <summary>Appends a string (null appends nothing).</summary>
        public CharBuffer Append(string value)
        {
            if (value == null)
            {
                return this;
            }

            for (int i = 0; i < value.Length; i++)
            {
                Append(value[i]);
            }

            return this;
        }

        /// <summary>Appends an integer in decimal, as <c>long.ToString(CultureInfo.InvariantCulture)</c> writes it.</summary>
        public CharBuffer Append(long value)
        {
            if (value < 0)
            {
                Append('-');
            }

            // Digits of the magnitude, kept negative so long.MinValue works; written from the most significant one,
            // so a full buffer cuts the last digits, as it cuts the end of a string.
            long rest = value > 0 ? -value : value;
            // The scale stays positive: long.MinValue / -1 overflows.
            long scale = 1;
            while (rest / 10 <= -scale)
            {
                scale *= 10;
            }

            for (; scale != 0; scale /= 10)
            {
                Append((char)('0' - (int)(rest / scale % 10)));
            }

            return this;
        }

        /// <summary>
        /// Appends <paramref name="value"/> / 10^<paramref name="decimals"/> with exactly that many decimals
        /// (1234, 3 → "1.234"; −5, 2 → "-0.05").
        /// </summary>
        public CharBuffer AppendDecimal(long value, int decimals)
        {
            if (decimals < 0 || decimals > 18)
            {
                throw new ArgumentOutOfRangeException(nameof(decimals), decimals, "0 … 18 decimals");
            }

            if (decimals == 0)
            {
                return Append(value);
            }

            long scale = 1;
            for (int i = 0; i < decimals; i++)
            {
                scale *= 10;
            }

            long whole = value / scale;
            long fraction = value % scale;
            if (value < 0)
            {
                Append('-');
                whole = -whole;
                fraction = -fraction;
            }

            Append(whole).Append('.');
            for (long digit = scale / 10; digit > 0; digit /= 10)
            {
                Append((char)('0' + (int)(fraction / digit % 10)));
            }

            return this;
        }

        /// <summary>Appends 8 lowercase hexadecimal digits ("0a1b2c3d").</summary>
        public CharBuffer AppendHex(uint value)
        {
            for (int shift = 28; shift >= 0; shift -= 4)
            {
                int digit = (int)((value >> shift) & 0xF);
                Append((char)(digit < 10 ? '0' + digit : 'a' + (digit - 10)));
            }

            return this;
        }

        /// <summary>The text (tests and logs; allocates).</summary>
        public override string ToString() => new string(_chars, 0, Length);
    }
}
