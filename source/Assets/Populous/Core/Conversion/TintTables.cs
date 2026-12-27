using System;
using System.Globalization;
using Populous.Formats.Levels;

namespace Populous.Conversion
{
    /// <summary>
    /// The 16 tint colours of every world, as palette indices: what the pictures blended over the screen (fire, smoke,
    /// sparkles, building flames, plan highlights) are drawn with. They are the ones of the reference look (the community's
    /// 1.5, whose <c>al0-w.dat</c> gives other colours than an unpatched copy: a darker fire, and tints 9-14, which the new
    /// tribes' sparkles use and the 1998 files leave black), so the conversion looks the same from any copy.
    /// </summary>
    public static class TintTables
    {
        /// <summary>Tints of a world.</summary>
        public const int Tints = 16;

        /// <summary>Bytes of a table: 256 strengths and tints × 256 screen colours.</summary>
        public const int TableBytes = 256 * 256;

        // One row per landscape (0 … 9, A … Z), two hexadecimal digits per tint.
        private static readonly string[] Rows =
        {
            "F59981E5DDEECE9264646422E7D56464", // 0
            "8B9A82E4DC9B6592A0A0A0899370A0A0", // 1
            "8B9A82E4DC532261A0A0A0899370A0A0", // 2
            "8B9A82E4DC3A4992A0A0A0899370A0A0", // 3
            "8B2682E4DC576392A0A0A0899370A0A0", // 4
            "8B9A82E4DC690572A0A0A0899370A0A0", // 5
            "8B9A82E4DC9BCD92A0A0A0899370A0A0", // 6
            "8B9A82E4DC9BCD92A0A0A08993FFA0A0", // 7
            "8B9A7EE4DC9BCD72A0A0A089937FA0A0", // 8
            "8B9A82E4DC9BCD92A0A0A0899370A0A0", // 9
            "8B9A82E4DC9BCD92A0A0A0899370A0A0", // A
            "8B9A82E4DC9B1D78A0A0A0899370A0A0", // B
            "8B9A82E4DC61CD78A0A0A0899370A0A0", // C
            "8B9A82E4DC522092A0A0A0899370A0A0", // D
            "8B9A70E4DC9B2B7DA0A0A089937FA0A0", // E
            "8B9A82E4DC9B0F92A0A0A08993FFA0A0", // F
            "8B9A82E4DC9B1592A0A0A089937EA0A0", // G
            "8B9A24E4DC9BCD1DA0A0A0899370A0A0", // H
            "8B9A6BE4DC9BCD2B0000008993700000", // I
            "8B9A32E4DC9BCD92A0A0A0899370A0A0", // J
            "8B9A2DE4DC9BCD73A0A0A089937FA0A0", // K
            "8B9A36E4DC9B35787F7F7F8993FF7F7F", // L
            "8B9A7DE4DC9BCD9270707089937F7070", // M
            "8B9A82E4DC1DCD92A0A0A08993FFA0A0", // N
            "8B9A19E4DC9BCD92A0A0A0899370A0A0", // O
            "8B9A7CE4DC1FCD76A0A0A08993FFA0A0", // P
            "8B7D82E4DC18CD92A0A0A0899370A0A0", // Q
            "8B9A82E4DC9BCD92A0A0A0899370A0A0", // R
            "8B9A82E4DC9B61927F7F7F8993FF7F7F", // S
            "8B9A82E4DC9BCD92A0A0A08993FFA0A0", // T
            "8B7E3BE4DC9B570BA0A0A08993FFA0A0", // U
            "8B9A77E4DC1ACD7DA0A0A08993FFA0A0", // V
            "8B9A77E4DC1ACD7DA0A0A08993FFA0A0", // W
            "8B9A82E4DC1ACD92A0A0A08993FFA0A0", // X
            "83998281DC1ACD92A0A0A06193FFA0A0", // Y
            "83997781DC1ACD7DA0A0A06193FFA0A0", // Z
        };

        /// <summary>The palette index of tint <paramref name="tint"/> (0 … 15) in a landscape.</summary>
        /// <exception cref="ArgumentOutOfRangeException">No such landscape or tint.</exception>
        public static byte IndexOf(byte landscape, int tint)
        {
            if (landscape >= LandscapeCode.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(landscape), landscape, "landscapes are 0 … 35");
            }

            if ((uint)tint >= Tints)
            {
                throw new ArgumentOutOfRangeException(nameof(tint), tint, "0 … 15");
            }

            return byte.Parse(Rows[landscape].Substring(tint * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A table laid out like the original's <c>al0-w.dat</c> with only the entries the decoders read: the colour of tint t at
        /// full strength over colour 0, at <c>((t · 16) + 15) · 256</c>. The rest is 0.
        /// </summary>
        public static byte[] TableOf(byte landscape)
        {
            var table = new byte[TableBytes];
            for (int tint = 0; tint < Tints; tint++)
            {
                table[((tint << 4) | 0x0F) << 8] = IndexOf(landscape, tint);
            }

            return table;
        }
    }
}
