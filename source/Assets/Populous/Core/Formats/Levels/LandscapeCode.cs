using System;

namespace Populous.Formats.Levels
{
    /// <summary>The original numbers its worlds (landscapes) 0 … 35 and names each with one character: 0-9, then A-Z.</summary>
    public static class LandscapeCode
    {
        /// <summary>Number of landscapes the one-character code can name.</summary>
        public const int Count = 36;

        /// <summary>12 → 'C', 28 → 'S'.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The number is 36 or more.</exception>
        public static char ToLetter(byte landscape)
        {
            if (landscape >= Count)
            {
                throw new ArgumentOutOfRangeException(nameof(landscape), landscape, "landscapes are 0 … 35");
            }

            return landscape < 10 ? (char)('0' + landscape) : (char)('A' + (landscape - 10));
        }

        /// <summary>'C' → 12 (letters are case-insensitive).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Not 0-9 or A-Z.</exception>
        public static byte FromLetter(char letter)
        {
            if (letter >= '0' && letter <= '9')
            {
                return (byte)(letter - '0');
            }

            if (letter >= 'a' && letter <= 'z')
            {
                letter = (char)(letter - 'a' + 'A');
            }

            if (letter >= 'A' && letter <= 'Z')
            {
                return (byte)(letter - 'A' + 10);
            }

            throw new ArgumentOutOfRangeException(nameof(letter), letter, "a landscape code is 0-9 or A-Z");
        }
    }
}
