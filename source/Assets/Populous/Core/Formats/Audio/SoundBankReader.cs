using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Audio
{
    /// <summary>
    /// Reads the original <c>.sdt</c> sample banks (<c>Soundd2.sdt</c>, <c>POPfightnew.sdt</c>, the drones and drums): u32
    /// count, u32 header offsets, 40-byte headers each followed by raw 16-bit mono PCM. The bank keeps the file; nothing is
    /// copied.
    /// </summary>
    public static class SoundBankReader
    {
        /// <summary>Size of an entry header.</summary>
        public const int HeaderSize = 40;

        /// <summary>Reads a bank.</summary>
        /// <exception cref="OriginalFormatException">The file does not have the bank's shape.</exception>
        public static SoundBank Read(byte[] file, string sourceName)
        {
            if (file == null)
            {
                throw new ArgumentNullException(nameof(file));
            }

            var reader = new LittleEndianReader(file, sourceName);
            int count = reader.ReadInt32();
            if (count <= 0 || count > (file.Length - 4) / 4)
            {
                throw reader.ErrorAt(0, "bad entry count " + count);
            }

            var offsets = new int[count];
            for (int i = 0; i < count; i++)
            {
                offsets[i] = reader.ReadInt32();
            }

            var entries = new SoundBankEntry[count];
            for (int i = 0; i < count; i++)
            {
                int header = offsets[i];
                if (header < 4 + count * 4 || header > file.Length - HeaderSize)
                {
                    throw reader.ErrorAt(4 + i * 4, "entry " + i + " header offset " + header + " outside the file");
                }

                reader.Seek(header);
                int size = reader.ReadInt32();
                if (size != HeaderSize)
                {
                    throw reader.ErrorAt(header, "entry " + i + " header size " + size + ", expected " + HeaderSize);
                }

                int length = reader.ReadInt32();
                string name = NameOf(reader.ReadBytes(16));
                int rate = reader.ReadUInt16();
                int bits = reader.ReadByte();
                byte flags = reader.ReadByte();
                reader.Skip(4);
                int loopStart = reader.ReadInt32();
                int loopEnd = reader.ReadInt32();
                bool alias = (flags & SoundBankEntry.AliasFlag) != 0;
                int data = header + HeaderSize;
                if (!alias && (length < 0 || data + length > file.Length))
                {
                    throw reader.ErrorAt(header + 4, "entry " + i + " (" + name + ") data of " + length + " bytes past the end");
                }

                if (bits != 16)
                {
                    throw reader.ErrorAt(header + 0x1a, "entry " + i + " (" + name + ") has " + bits + " bits, expected 16");
                }

                entries[i] = new SoundBankEntry(i, name, alias ? -1 : data, length, rate, bits, flags, loopStart, loopEnd);
            }

            return new SoundBank(sourceName, file, entries);
        }

        private static string NameOf(ReadOnlySpan<byte> raw)
        {
            int end = raw.IndexOf((byte)0);
            if (end < 0)
            {
                end = raw.Length;
            }

            var chars = new char[end];
            for (int i = 0; i < end; i++)
            {
                chars[i] = (char)raw[i];
            }

            return new string(chars);
        }
    }
}
