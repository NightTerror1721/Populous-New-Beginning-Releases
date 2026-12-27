using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Formats.Binary;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Reads the original's <c>data/smoke.txt</c> ("smoke offsets for non-blue buildings"): lines <c>SMOKE building orient x y
    /// z</c>, building 0 … 29 and orient 0 … 3, '#' starts a comment. Pure.
    /// </summary>
    public static class SmokeOffsetsReader
    {
        /// <summary>World units per file unit (in the original: value &lt;&lt; 2).</summary>
        public const int Scale = 4;

        /// <summary>Building indices of the file.</summary>
        public const int Buildings = 30;

        /// <summary>Values of a record's offsets: (x, height, z) for each heading quarter, world units.</summary>
        public const int Values = 12;

        // the object record of each building index.
        private static readonly int[] Records =
        {
            0x50, 0x51, 0x52,
            0x6e, 0x6f, 0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76,
            0x7a, 0x7b, 0x7c, 0x7d, 0x7e, 0x7f, 0x80, 0x81, 0x82,
            0x86, 0x87, 0x88, 0x89, 0x8a, 0x8b, 0x8c, 0x8d, 0x8e,
        };

        /// <summary>The object record of building index <paramref name="building"/> (0 … 29), or −1.</summary>
        public static int RecordOf(int building) => building >= 0 && building < Records.Length ? Records[building] : -1;

        /// <summary>
        /// The offsets by object record: <see cref="Values"/> world units each, (x, height, z) per heading quarter; records the
        /// file leaves out are absent.
        /// </summary>
        /// <exception cref="OriginalFormatException">A SMOKE line that is not six fields of whole numbers, or out of range.</exception>
        public static Dictionary<int, int[]> Read(string text, string sourceName)
        {
            var offsets = new Dictionary<int, int[]>();
            if (text == null)
            {
                return offsets;
            }

            string[] lines = text.Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n];
                int hash = line.IndexOf('#');
                if (hash >= 0)
                {
                    line = line.Substring(0, hash);
                }

                string[] fields = line.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length == 0)
                {
                    continue;
                }

                if (!string.Equals(fields[0], "SMOKE", StringComparison.OrdinalIgnoreCase) || fields.Length != 6 || !TryInt(fields[1], out int building) || !TryInt(fields[2], out int orient) || !TryInt(fields[3], out int x)
                    || !TryInt(fields[4], out int y) || !TryInt(fields[5], out int z) || RecordOf(building) < 0 || orient < 0 || orient > 3)
                {
                    throw new OriginalFormatException(sourceName, n + 1, "line: expected SMOKE building(0-29) orient(0-3) x y z");
                }

                int record = RecordOf(building);
                if (!offsets.TryGetValue(record, out int[] values))
                {
                    values = new int[Values];
                    offsets[record] = values;
                }

                values[orient * 3] = x * Scale;
                values[(orient * 3) + 1] = y * Scale;
                values[(orient * 3) + 2] = z * Scale;
            }

            return offsets;
        }

        private static bool TryInt(string field, out int value) =>
            int.TryParse(field, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }
}
