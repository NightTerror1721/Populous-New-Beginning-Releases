using System;
using System.Buffers.Binary;

namespace Populous.Formats.Audio
{
    /// <summary>RIFF/WAVE files of 16-bit PCM: writes the bank samples' (plan F14.1) and reads the samples of any.</summary>
    public static class WaveFile
    {
        /// <summary>Size of the header written before the data.</summary>
        public const int HeaderSize = 44;

        /// <summary>A WAV file of <paramref name="pcm16"/> (little-endian 16-bit samples, interleaved when stereo).</summary>
        public static byte[] Pcm16(ReadOnlySpan<byte> pcm16, int rate, int channels = 1)
        {
            if (rate <= 0 || channels < 1 || channels > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(rate), "rate > 0, 1 or 2 channels");
            }

            int length = pcm16.Length & ~1;
            var file = new byte[HeaderSize + length];
            Span<byte> h = file;
            Ascii(h, 0, "RIFF");
            BinaryPrimitives.WriteInt32LittleEndian(h.Slice(4), 36 + length);
            Ascii(h, 8, "WAVE");
            Ascii(h, 12, "fmt ");
            BinaryPrimitives.WriteInt32LittleEndian(h.Slice(16), 16);
            BinaryPrimitives.WriteInt16LittleEndian(h.Slice(20), 1);
            BinaryPrimitives.WriteInt16LittleEndian(h.Slice(22), (short)channels);
            BinaryPrimitives.WriteInt32LittleEndian(h.Slice(24), rate);
            BinaryPrimitives.WriteInt32LittleEndian(h.Slice(28), rate * channels * 2);
            BinaryPrimitives.WriteInt16LittleEndian(h.Slice(32), (short)(channels * 2));
            BinaryPrimitives.WriteInt16LittleEndian(h.Slice(34), 16);
            Ascii(h, 36, "data");
            BinaryPrimitives.WriteInt32LittleEndian(h.Slice(40), length);
            pcm16.Slice(0, length).CopyTo(h.Slice(HeaderSize));
            return file;
        }

        /// <summary>The samples of a WAV file; false when it is not one, or not 16-bit PCM.</summary>
        public static bool TryReadPcm16(ReadOnlySpan<byte> file, out int channels, out int rate, out short[] samples)
        {
            const int ChunkHeader = 8;
            const int FormatSize = 16;
            channels = 0;
            rate = 0;
            samples = null;
            if (file.Length < 12 || !Is(file, 0, "RIFF") || !Is(file, 8, "WAVE"))
            {
                return false;
            }

            int at = 12;
            while (file.Length - at >= ChunkHeader)
            {
                int body = at + ChunkHeader;
                uint said = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(at + 4));
                int size = (int)Math.Min(said, (uint)(file.Length - body)); // a cut file plays what it has
                if (Is(file, at, "fmt ") && size >= FormatSize)
                {
                    const int Pcm = 1;
                    channels = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body + 2));
                    rate = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(body + 4));
                    if (BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body)) != Pcm || BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(body + 14)) != 16
                        || channels < 1 || channels > 2 || rate <= 0)
                    {
                        return false;
                    }
                }
                else if (Is(file, at, "data") && channels > 0)
                {
                    samples = new short[size / (2 * channels) * channels];
                    for (int i = 0; i < samples.Length; i++)
                    {
                        samples[i] = BinaryPrimitives.ReadInt16LittleEndian(file.Slice(body + (i * 2)));
                    }

                    return true;
                }

                int next = body + size + (size & 1); // chunks start at even bytes
                if (next > file.Length)
                {
                    return false;
                }

                at = next;
            }

            return false;
        }

        private static bool Is(ReadOnlySpan<byte> file, int at, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (file[at + i] != text[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static void Ascii(Span<byte> span, int at, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                span[at + i] = (byte)text[i];
            }
        }
    }
}
