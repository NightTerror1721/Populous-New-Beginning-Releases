using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// Decoder of <c>levl*.ver</c>: byte 0 = format version, bytes 1-3 zero, then two 32-byte zero-terminated texts at
    /// offsets 4 (tool) and 36 (build date).
    /// </summary>
    public static class LevelVersionReader
    {
        /// <summary>Size of the file.</summary>
        public const int FileBytes = 68;

        private const int TextBytes = 32;

        /// <summary>Reads a 68-byte <c>.ver</c>.</summary>
        /// <exception cref="OriginalFormatException">Not 68 bytes.</exception>
        public static OriginalLevelVersion Read(ReadOnlySpan<byte> ver, string sourceName)
        {
            var reader = new LittleEndianReader(ver, sourceName);
            if (ver.Length != FileBytes)
            {
                throw reader.Error("a level version file has " + FileBytes + " bytes, this one " + ver.Length);
            }

            byte version = reader.ReadByte();
            reader.Skip(3);
            string tool = reader.ReadFixedText(TextBytes);
            string date = reader.ReadFixedText(TextBytes);
            reader.ExpectEnd();
            return new OriginalLevelVersion(version, tool, date);
        }
    }
}
