using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Levels
{
    /// <summary>Decoder of <c>levl*.dat</c>. Stateless; every method is a pure function of its input.</summary>
    public static class LevelReader
    {
        /// <summary>Reads the 32,768-byte height block at offset 0 (present in every format version).</summary>
        /// <exception cref="OriginalFormatException">The data is too short or a height is above 1,024.</exception>
        public static OriginalHeightMap ReadHeights(ReadOnlySpan<byte> dat, string sourceName)
        {
            var reader = new LittleEndianReader(dat, sourceName);
            return ReadHeights(ref reader);
        }

        /// <summary>Reads a whole <c>.dat</c> of the given version (10: no tail; 11: with the 150-byte tail).</summary>
        /// <exception cref="OriginalFormatException">Wrong size, an unsupported version or a height above 1,024.</exception>
        public static OriginalLevel Read(ReadOnlySpan<byte> dat, OriginalLevelVersion version, string sourceName)
        {
            if (version == null)
            {
                throw new ArgumentNullException(nameof(version));
            }

            var reader = new LittleEndianReader(dat, sourceName);
            if (!version.HasObjects)
            {
                throw reader.Error("level format version " + version.Version + " is not supported (10 or 11)");
            }

            int expected = version.HasTail ? LevelFileLayout.FileBytesV11 : LevelFileLayout.FileBytesWithoutTail;
            if (dat.Length != expected)
            {
                throw reader.Error("a version " + version.Version + " level has " + expected + " bytes, the file has " + dat.Length);
            }

            OriginalHeightMap heights = ReadHeights(ref reader);
            byte[] layerA = reader.ReadBytes(LevelFileLayout.CellLayerBytes).ToArray();
            byte[] layerB = reader.ReadBytes(LevelFileLayout.CellLayerBytes).ToArray();
            byte[] noAccess = reader.ReadBytes(LevelFileLayout.CellLayerBytes).ToArray();

            var tribes = new OriginalTribeRecord[LevelFileLayout.TribeRecordCount];
            for (int t = 0; t < tribes.Length; t++)
            {
                ushort x = reader.ReadUInt16();
                ushort z = reader.ReadUInt16();
                tribes[t] = new OriginalTribeRecord(x, z, reader.ReadBytes(LevelFileLayout.TribeRecordBytes - 4).ToArray());
            }

            byte[] sunlight = reader.ReadBytes(LevelFileLayout.SunlightBytes).ToArray();

            var objects = new List<OriginalObject>(256);
            for (int i = 0; i < LevelFileLayout.ObjectRecordCount; i++)
            {
                byte model = reader.ReadByte();
                var type = (OriginalObjectType)reader.ReadByte();
                byte owner = reader.ReadByte();
                ushort x = reader.ReadUInt16();
                ushort z = reader.ReadUInt16();
                ReadOnlySpan<byte> data = reader.ReadBytes(LevelFileLayout.ObjectDataBytes);
                if (type != OriginalObjectType.None)
                {
                    objects.Add(new OriginalObject(i, model, type, owner, x, z, data.ToArray()));
                }
            }

            byte[] tail = version.HasTail ? reader.ReadBytes(LevelFileLayout.TailBytes).ToArray() : null;
            reader.ExpectEnd();
            return new OriginalLevel(heights, layerA, layerB, noAccess, tribes, sunlight, objects.ToArray(), tail);
        }

        internal static OriginalHeightMap ReadHeights(ref LittleEndianReader reader)
        {
            if (reader.Remaining < LevelFileLayout.HeightsBytes)
            {
                throw reader.Error("a level needs " + LevelFileLayout.HeightsBytes + " bytes of heights, the file has " + reader.Remaining);
            }

            var heights = new ushort[LevelFileLayout.CellCount];
            for (int i = 0; i < heights.Length; i++)
            {
                int offset = reader.Position;
                ushort value = reader.ReadUInt16();
                if (value > LevelFileLayout.MaxHeight)
                {
                    throw reader.ErrorAt(offset, "height " + value + " of cell (" + (i % LevelFileLayout.Side) + ", "
                        + (i / LevelFileLayout.Side) + ") is above " + LevelFileLayout.MaxHeight);
                }

                heights[i] = value;
            }

            return new OriginalHeightMap(heights);
        }
    }
}
