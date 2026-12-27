using System;

namespace Populous.Formats.Constants
{
    /// <summary>
    /// The obfuscation of <c>constant.dat</c>. A file that starts with the marker <c>"@~"</c> is encoded with <c>plain[i] =
    /// ~(data[i] XOR (1 &lt;&lt; ((i − 3) &amp; 7)))</c>, which is the same as a repeating 8-byte XOR key <c>DF BF 7F FE FD FB
    /// F7 EF</c> aligned to byte 0. Any other file is plain text. This is obfuscation (a fixed key known to everyone), not
    /// encryption.
    /// </summary>
    public static class ConstantsCipher
    {
        private const byte MarkerFirst = (byte)'@';
        private const byte MarkerSecond = (byte)'~';
        private const byte Space = (byte)' ';

        /// <summary>True when the file starts with the "@~" marker.</summary>
        public static bool IsEncoded(ReadOnlySpan<byte> file) =>
            file.Length >= 2 && file[0] == MarkerFirst && file[1] == MarkerSecond;

        /// <summary>
        /// Decodes into a new array. The two marker bytes become spaces, as the game does. A file without the marker
        /// is returned as a plain copy.
        /// </summary>
        public static byte[] Decode(ReadOnlySpan<byte> file)
        {
            byte[] plain = file.ToArray();
            if (!IsEncoded(file))
            {
                return plain;
            }

            plain[0] = Space;
            plain[1] = Space;
            for (int i = 2; i < plain.Length; i++)
            {
                plain[i] = unchecked((byte)~(plain[i] ^ (1 << ((i - 3) & 7))));
            }

            return plain;
        }
    }
}
