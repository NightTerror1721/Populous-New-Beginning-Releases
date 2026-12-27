using System;

namespace Populous.Formats.Video
{
    /// <summary>
    /// The variable-length codes of ISO 11172-2 (MPEG-1 video, tables B.5 and B.14) that a <c>.TGQ</c> picture is written with,
    /// as tables indexed by the next bits.
    /// </summary>
    internal static class MpegBlockCodes
    {
        /// <summary>Bits that index <see cref="Coefficients"/>, the longest code without its sign.</summary>
        public const int CoefficientBits = 16;

        /// <summary>Bits that index the size tables.</summary>
        public const int SizeBits = 8;

        /// <summary>Run of the code that ends a block.</summary>
        public const int EndOfBlock = 63;

        /// <summary>Run of the code after which the run and the level are written in full.</summary>
        public const int Escape = 62;

        // Runs and levels of each group of codes: the codes of a group have the same length and go down one by one.
        private static readonly byte[] Two = { 0, 1, EndOfBlock, 0 };
        private static readonly byte[] Three = { 1, 1 };
        private static readonly byte[] Four = { 2, 1, 0, 2 };
        private static readonly byte[] Five = { 3, 1, 4, 1, 0, 3 };
        private static readonly byte[] Six = { 5, 1, 1, 2, 6, 1, 7, 1 };
        private static readonly byte[] Seven = { 8, 1, 0, 4, 9, 1, 2, 2 };
        private static readonly byte[] Eight = { 10, 1, 0, 5, 1, 3, 3, 2, 11, 1, 12, 1, 0, 6, 13, 1 };
        private static readonly byte[] Ten = { 4, 2, 14, 1, 15, 1, 1, 4, 2, 3, 0, 7, 5, 2, 16, 1 };

        private static readonly byte[] Twelve =
        {
            17, 1, 6, 2, 0, 8, 3, 3, 1, 5, 18, 1, 19, 1, 0, 9, 20, 1, 21, 1, 7, 2, 2, 4, 0, 10, 4, 3, 8, 2, 0, 11,
        };

        private static readonly byte[] Thirteen =
        {
            22, 1, 23, 1, 24, 1, 25, 1, 26, 1, 0, 12, 0, 13, 0, 14, 0, 15, 1, 6, 1, 7, 2, 5, 3, 4, 5, 3, 9, 2, 10, 2,
        };

        private static readonly byte[] Fourteen =
        {
            0, 16, 0, 17, 0, 18, 0, 19, 0, 20, 0, 21, 0, 22, 0, 23, 0, 24, 0, 25, 0, 26, 0, 27, 0, 28, 0, 29, 0, 30, 0, 31,
        };

        private static readonly byte[] Fifteen =
        {
            1, 8, 1, 9, 1, 10, 1, 11, 1, 12, 1, 13, 1, 14, 0, 32, 0, 33, 0, 34, 0, 35, 0, 36, 0, 37, 0, 38, 0, 39, 0, 40,
        };

        private static readonly byte[] Sixteen =
        {
            27, 1, 28, 1, 29, 1, 30, 1, 31, 1, 11, 2, 12, 2, 13, 2, 14, 2, 15, 2, 16, 2, 6, 3, 1, 15, 1, 16, 1, 17, 1, 18,
        };

        /// <summary>By the next 16 bits: length, run (from bit 8) and level (from bit 16) of the code; 0 when it is none.</summary>
        public static readonly int[] Coefficients = MakeCoefficients();

        /// <summary>By the next 8 bits: length and size (from bit 8) of a brightness block's first number.</summary>
        public static readonly int[] LumaSizes = MakeSizes("100", "00", "01", "101", "110", "1110", "11110", "111110", "1111110");

        /// <summary>By the next 8 bits: length and size (from bit 8) of a colour block's first number.</summary>
        public static readonly int[] ChromaSizes = MakeSizes("00", "01", "10", "110", "1110", "11110", "111110", "1111110", "11111110");

        private static int[] MakeCoefficients()
        {
            var table = new int[1 << CoefficientBits];
            AddGroup(table, 2, 3, Two);
            AddGroup(table, 3, 3, Three);
            AddGroup(table, 4, 5, Four);
            AddGroup(table, 5, 7, Five);
            AddGroup(table, 6, 7, Six);
            AddGroup(table, 7, 7, Seven);
            AddGroup(table, 8, 39, Eight);
            AddGroup(table, 10, 15, Ten);
            AddGroup(table, 12, 31, Twelve);
            AddGroup(table, 13, 31, Thirteen);
            AddGroup(table, 14, 31, Fourteen);
            AddGroup(table, 15, 31, Fifteen);
            AddGroup(table, 16, 31, Sixteen);
            Add(table, CoefficientBits, 1, 6, Escape << 8);
            return table;
        }

        private static void AddGroup(int[] table, int length, int firstCode, byte[] runsAndLevels)
        {
            for (int i = 0; i < runsAndLevels.Length; i += 2)
            {
                Add(table, CoefficientBits, firstCode - (i / 2), length, (runsAndLevels[i] << 8) | (runsAndLevels[i + 1] << 16));
            }
        }

        private static int[] MakeSizes(params string[] codes)
        {
            var table = new int[1 << SizeBits];
            for (int size = 0; size < codes.Length; size++)
            {
                Add(table, SizeBits, Convert.ToInt32(codes[size], 2), codes[size].Length, size << 8);
            }

            return table;
        }

        // Every index that starts with the code gives it.
        private static void Add(int[] table, int bits, int code, int length, int value)
        {
            int rest = bits - length;
            for (int i = 0; i < 1 << rest; i++)
            {
                table[(code << rest) | i] = value | length;
            }
        }
    }
}
