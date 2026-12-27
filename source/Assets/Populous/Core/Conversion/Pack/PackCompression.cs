using System;
using System.IO;
using System.IO.Compression;
using Populous.Data.Content;

namespace Populous.Conversion.Pack
{
    /// <summary>
    /// Deflate for one entry at a time, so opening a family costs its small compressed size and each picture is expanded when
    /// it is asked for.
    /// </summary>
    internal static class PackCompression
    {
        /// <summary>The compressed bytes, or <paramref name="bytes"/> itself when that saves less than a tenth.</summary>
        public static byte[] Compress(byte[] bytes)
        {
            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
                {
                    deflate.Write(bytes, 0, bytes.Length);
                }

                return output.Length < bytes.Length - (bytes.Length / 10) ? output.ToArray() : bytes;
            }
        }

        /// <summary>The <paramref name="length"/> bytes <see cref="Compress"/> was given.</summary>
        /// <exception cref="ContentFormatException">They are damaged.</exception>
        public static byte[] Expand(byte[] stored, int length, string key)
        {
            if (stored.Length == length)
            {
                return stored;
            }

            var bytes = new byte[length];
            try
            {
                using (var deflate = new DeflateStream(new MemoryStream(stored, false), CompressionMode.Decompress))
                {
                    int read = 0;
                    while (read < length)
                    {
                        int n = deflate.Read(bytes, read, length - read);
                        if (n == 0)
                        {
                            throw new ContentFormatException(key, "has " + read + " bytes of " + length);
                        }

                        read += n;
                    }
                }
            }
            catch (InvalidDataException e)
            {
                throw new ContentFormatException(key, "its compressed bytes are damaged", e);
            }

            return bytes;
        }
    }
}
