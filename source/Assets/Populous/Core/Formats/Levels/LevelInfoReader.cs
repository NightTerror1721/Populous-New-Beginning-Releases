using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// Decoder of <c>levl*.inf</c>: a 32-bit length followed by that many bytes of Latin-1 text (a trailing zero is
    /// dropped). The 5-byte files of the shipped levels mean "no description", and so do the 0-byte files of ten
    /// <c>levluw</c> levels (anything shorter than the length field).
    /// </summary>
    public static class LevelInfoReader
    {
        /// <summary>Reads the description; "" when there is none.</summary>
        /// <exception cref="OriginalFormatException">The length goes past the end of the file.</exception>
        public static string Read(ReadOnlySpan<byte> inf, string sourceName)
        {
            if (inf.Length < sizeof(uint))
            {
                return string.Empty;
            }

            var reader = new LittleEndianReader(inf, sourceName);
            uint length = reader.ReadUInt32();
            if (length > reader.Remaining)
            {
                throw reader.ErrorAt(0, "the description length " + length + " goes past the end of the file (" + reader.Remaining + " bytes left)");
            }

            ReadOnlySpan<byte> text = reader.ReadBytes((int)length);
            int zero = text.IndexOf((byte)0);
            if (zero >= 0)
            {
                text = text.Slice(0, zero);
            }

            return LittleEndianReader.Latin1(text);
        }
    }
}
