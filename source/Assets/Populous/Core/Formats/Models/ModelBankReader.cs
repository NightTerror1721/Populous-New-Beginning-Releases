using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Reads one object bank of the original: <c>OBJS0-k.DAT</c> (54-byte records), <c>FACS0-k.DAT</c> (60-byte faces) and
    /// <c>PNTS0-k.DAT</c> (6-byte points), none with a header. A record's first face and first point are 1-based indices into
    /// the other two files; a face's corners are 0-based points of its object. Every index is checked, so a built bank never
    /// points outside its lists.
    /// </summary>
    public static class ModelBankReader
    {
        /// <summary>Bytes of an object record.</summary>
        public const int ObjectBytes = 54;

        /// <summary>Bytes of a face.</summary>
        public const int FaceBytes = 60;

        /// <summary>Bytes of a point.</summary>
        public const int PointBytes = 6;

        /// <summary>Decodes a bank.</summary>
        /// <exception cref="OriginalFormatException">A size that is not a whole number of records, or an index outside its list.</exception>
        public static OriginalModelBank Read(int bank, ReadOnlySpan<byte> objects, ReadOnlySpan<byte> faces, ReadOnlySpan<byte> points,
            string sourceName)
        {
            CheckSize(objects, ObjectBytes, sourceName + " objects");
            CheckSize(faces, FaceBytes, sourceName + " faces");
            CheckSize(points, PointBytes, sourceName + " points");

            var pointList = new OriginalModelPoint[points.Length / PointBytes];
            var pointReader = new LittleEndianReader(points, sourceName + " points");
            for (int i = 0; i < pointList.Length; i++)
            {
                pointList[i] = new OriginalModelPoint(pointReader.ReadInt16(), pointReader.ReadInt16(), pointReader.ReadInt16());
            }

            var faceList = new OriginalModelFace[faces.Length / FaceBytes];
            for (int i = 0; i < faceList.Length; i++)
            {
                faceList[i] = ReadFace(faces, i, sourceName + " faces");
            }

            var objectList = new OriginalModel[objects.Length / ObjectBytes];
            var reader = new LittleEndianReader(objects, sourceName + " objects");
            for (int i = 0; i < objectList.Length; i++)
            {
                int record = i * ObjectBytes;
                reader.Seek(record);
                int flags = reader.ReadUInt16();
                int faceCount = reader.ReadInt16();
                int pointCount = reader.ReadInt16();
                reader.Seek(record + 0x0C);
                int scale = reader.ReadInt32();
                // 1-based in the file; done in long so a corrupt 0x80000000 cannot wrap into a valid-looking index.
                long firstFace = (long)reader.ReadInt32() - 1;
                reader.Skip(4);
                long firstPoint = (long)reader.ReadInt32() - 1;
                reader.Seek(record + 0x20);
                int minX = reader.ReadInt16();
                reader.Seek(record + 0x24);
                int minZ = reader.ReadInt16();
                reader.Seek(record + 0x2c);
                uint shapes = reader.ReadUInt32();
                int offsetX = reader.ReadInt16();
                reader.Seek(record + 0x34);
                int offsetZ = reader.ReadInt16();

                var item = new OriginalModel(flags, (int)Math.Max(firstFace, -1), faceCount, (int)Math.Max(firstPoint, -1), pointCount, scale,
                    minX, minZ, offsetX, offsetZ, shapes);
                if (!item.IsEmpty)
                {
                    Check(item, i, faceList, pointList.Length, reader);
                }

                objectList[i] = item;
            }

            return new OriginalModelBank(bank, objectList, faceList, pointList);
        }

        private static OriginalModelFace ReadFace(ReadOnlySpan<byte> faces, int index, string sourceName)
        {
            int offset = index * FaceBytes;
            var reader = new LittleEndianReader(faces.Slice(offset, FaceBytes), sourceName);
            reader.Skip(2);
            int tile = reader.ReadInt16();
            int flags = reader.ReadUInt16();
            int corners = reader.ReadByte();
            int mode = reader.ReadByte();
            if (corners != 0 && corners != 3 && corners != 4)
            {
                throw new OriginalFormatException(sourceName, offset + 6, "face " + index + " has " + corners + " corners");
            }

            var u = new int[corners];
            var v = new int[corners];
            for (int c = 0; c < 4; c++)
            {
                int cu = reader.ReadInt32();
                int cv = reader.ReadInt32();
                if (c < corners)
                {
                    u[c] = cu;
                    v[c] = cv;
                }
            }

            var pointIndices = new int[corners];
            for (int c = 0; c < 4; c++)
            {
                int p = reader.ReadInt16();
                if (c < corners)
                {
                    pointIndices[c] = p;
                }
            }

            reader.Skip(FaceBytes - 2 - 48);
            int sortBias = (sbyte)reader.ReadByte(); // depth bias in buckets
            int stageMask = reader.ReadByte(); // construction stage bits (the original Bldg stage look)
            return new OriginalModelFace(tile, flags, mode, pointIndices, u, v, stageMask, sortBias);
        }

        private static void Check(in OriginalModel item, int number, OriginalModelFace[] faces, int pointCount, LittleEndianReader reader)
        {
            int record = number * ObjectBytes;
            if (item.FirstFace < 0 || item.FaceCount < 0 || (long)item.FirstFace + item.FaceCount > faces.Length)
            {
                throw reader.ErrorAt(record + 0x10, "object " + number + " faces " + (item.FirstFace + 1) + " + " + item.FaceCount
                    + " are outside the " + faces.Length + " faces of the bank");
            }

            if (item.FirstPoint < 0 || item.PointCount < 0 || (long)item.FirstPoint + item.PointCount > pointCount)
            {
                throw reader.ErrorAt(record + 0x18, "object " + number + " points " + (item.FirstPoint + 1) + " + " + item.PointCount
                    + " are outside the " + pointCount + " points of the bank");
            }

            for (int f = 0; f < item.FaceCount; f++)
            {
                OriginalModelFace face = faces[item.FirstFace + f];
                for (int c = 0; c < face.CornerCount; c++)
                {
                    int p = face.PointAt(c);
                    if (p < 0 || p >= item.PointCount)
                    {
                        throw reader.ErrorAt(record, "object " + number + " face " + f + " corner " + c + " uses point " + p
                            + " of " + item.PointCount);
                    }
                }
            }
        }

        private static void CheckSize(ReadOnlySpan<byte> file, int recordBytes, string what)
        {
            if (file.Length % recordBytes != 0)
            {
                throw new OriginalFormatException(what, 0, file.Length + " bytes is not a whole number of " + recordBytes + "-byte records");
            }
        }
    }
}
