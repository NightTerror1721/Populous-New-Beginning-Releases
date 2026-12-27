using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Reads <c>objects/shapes.dat</c>: 64 records of 48 bytes, then the masks.
    /// </summary>
    public static class ShapesReader
    {
        /// <summary>Records in the file.</summary>
        public const int ShapeCount = 64;

        /// <summary>Bytes of a record.</summary>
        public const int RecordBytes = 48;

        private const int SmokeOffset = 0x1a;
        private const int AttachOffset = 8;
        private const int MaxAttachPoints = 6;
        private const int MaxSmokePoints = 6;

        /// <summary>Decodes the file.</summary>
        /// <exception cref="OriginalFormatException">Too short, or a mask outside the file.</exception>
        public static OriginalShape[] Read(ReadOnlySpan<byte> file, string sourceName)
        {
            int masksStart = ShapeCount * RecordBytes;
            if (file.Length < masksStart)
            {
                throw new OriginalFormatException(sourceName, 0, "a shapes file holds " + ShapeCount + " records of " + RecordBytes + " bytes");
            }

            var reader = new LittleEndianReader(file, sourceName);
            var shapes = new OriginalShape[ShapeCount];
            for (int i = 0; i < ShapeCount; i++)
            {
                int record = i * RecordBytes;
                reader.Seek(record);
                int width = reader.ReadByte();
                int depth = reader.ReadByte();
                int anchorX = reader.ReadByte();
                int anchorZ = reader.ReadByte();
                int spawnX = reader.ReadSByte();
                int spawnZ = reader.ReadSByte();
                int entranceX = reader.ReadSByte();
                int entranceZ = reader.ReadSByte();
                // Attach points at +8: up to 6 × (x, height, z) bytes; all zero = none.
                reader.Seek(record + AttachOffset);
                var attach = new int[MaxAttachPoints * 3];
                int attachCount = 0;
                for (int k = 0; k < MaxAttachPoints; k++)
                {
                    int ax = reader.ReadByte();
                    int ah = reader.ReadByte();
                    int az = reader.ReadByte();
                    if (ax == 0 && ah == 0 && az == 0)
                    {
                        break;
                    }

                    attach[attachCount * 3] = ax;
                    attach[(attachCount * 3) + 1] = ah;
                    attach[(attachCount * 3) + 2] = az;
                    attachCount++;
                }

                Array.Resize(ref attach, attachCount * 3);
                reader.Seek(record + SmokeOffset);
                // Six (x, fire size - 1, z) triples; an all-zero triple is skipped, not an end.
                var smoke = new int[MaxSmokePoints * 3];
                int smokeCount = 0;
                for (int k = 0; k < MaxSmokePoints; k++)
                {
                    int x = reader.ReadByte();
                    int s = reader.ReadByte();
                    int z = reader.ReadByte();
                    if (x == 0 && s == 0 && z == 0)
                    {
                        continue;
                    }

                    smoke[smokeCount * 3] = x;
                    smoke[(smokeCount * 3) + 1] = s;
                    smoke[(smokeCount * 3) + 2] = z;
                    smokeCount++;
                }

                reader.Seek(record + 0x2c);
                long maskOffset = masksStart + (long)reader.ReadUInt32();
                int cells = width * depth;
                if (maskOffset + cells > file.Length)
                {
                    throw reader.ErrorAt(record + 0x2c, "shape " + i + " mask (" + cells + " bytes at " + maskOffset + ") is outside the file");
                }

                byte[] mask = file.Slice((int)maskOffset, cells).ToArray();
                Array.Resize(ref smoke, smokeCount * 3);
                shapes[i] = new OriginalShape(width, depth, anchorX, anchorZ, spawnX, spawnZ, entranceX, entranceZ, smoke, mask, attach);
            }

            return shapes;
        }
    }
}
