using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// Reads a <c>PSFB</c> sprite bank: the text <c>PSFB</c>, a u32 count, then one record per sprite (u16 width, u16 height,
    /// u32 offset of its data from the start of the file). Each row of a sprite is a run list of signed bytes: n &gt; 0 copies
    /// n palette indices, n &lt; 0 skips −n pixels, 0 ends the row.
    /// </summary>
    public static class SpriteBankReader
    {
        /// <summary>The first four bytes of a bank.</summary>
        public const string Magic = "PSFB";

        private const int HeaderBytes = 8;
        private const int RecordBytes = 8;

        /// <summary>Decodes every sprite of a bank.</summary>
        /// <exception cref="OriginalFormatException">Not a bank, or a sprite runs out of its row or of the file.</exception>
        public static OriginalSpriteBank Read(ReadOnlySpan<byte> file, string sourceName)
        {
            var reader = new LittleEndianReader(file, sourceName);
            if (file.Length < HeaderBytes || reader.ReadFixedText(4) != Magic)
            {
                throw new OriginalFormatException(sourceName, 0, "not a " + Magic + " sprite bank");
            }

            uint count = reader.ReadUInt32();
            if (count > (uint)((file.Length - HeaderBytes) / RecordBytes))
            {
                throw reader.ErrorAt(4, "sprite count " + count + " does not fit the file");
            }

            var sprites = new OriginalSprite[count];
            for (int i = 0; i < sprites.Length; i++)
            {
                int recordOffset = HeaderBytes + (i * RecordBytes);
                reader.Seek(recordOffset);
                int width = reader.ReadUInt16();
                int height = reader.ReadUInt16();
                uint dataOffset = reader.ReadUInt32();
                sprites[i] = Decode(file, sourceName, i, width, height, dataOffset);
            }

            return new OriginalSpriteBank(sourceName, sprites);
        }

        private static OriginalSprite Decode(ReadOnlySpan<byte> file, string sourceName, int index, int width, int height,
            uint dataOffset)
        {
            if (width == 0 || height == 0)
            {
                return new OriginalSprite(width, height, Array.Empty<byte>(), Array.Empty<byte>());
            }

            // Checked before allocating, so a corrupt record cannot ask for gigabytes: every row ends with a byte of its
            // own, and one data byte covers at most 128 pixels of a row (a skip of -128 or a literal of 127 plus itself).
            int record = HeaderBytes + (index * RecordBytes);
            if (dataOffset >= (uint)file.Length)
            {
                throw new OriginalFormatException(sourceName, record,
                    "sprite " + index + " data offset " + dataOffset + " is past the end of the file");
            }

            long remaining = file.Length - (long)dataOffset;
            if (height > remaining || (long)width * height > remaining * 128L)
            {
                throw new OriginalFormatException(sourceName, record,
                    "sprite " + index + " size " + width + " x " + height + " does not fit the data left in the file");
            }

            var pixels = new byte[width * height];
            var opaque = new byte[width * height];

            int position = (int)dataOffset;
            for (int y = 0; y < height; y++)
            {
                int x = 0;
                while (true)
                {
                    if (position >= file.Length)
                    {
                        throw new OriginalFormatException(sourceName, position, "sprite " + index + " runs past the end of the file");
                    }

                    int run = unchecked((sbyte)file[position++]);
                    if (run == 0)
                    {
                        break;
                    }

                    if (run < 0)
                    {
                        x -= run;
                        continue;
                    }

                    if (x + run > width || position + run > file.Length)
                    {
                        throw new OriginalFormatException(sourceName, position - 1,
                            "sprite " + index + " row " + y + " copies past its width or the file");
                    }

                    int row = y * width;
                    for (int k = 0; k < run; k++)
                    {
                        pixels[row + x + k] = file[position + k];
                        opaque[row + x + k] = 1;
                    }

                    position += run;
                    x += run;
                }
            }

            return new OriginalSprite(width, height, pixels, opaque);
        }
    }
}
