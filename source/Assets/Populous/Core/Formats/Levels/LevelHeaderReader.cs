using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Levels
{
    /// <summary>Decoder of <c>levl*.hdr</c> (exactly 616 bytes).</summary>
    public static class LevelHeaderReader
    {
        private const int NameBytes = 32;

        /// <summary>Reads a header.</summary>
        /// <exception cref="OriginalFormatException">Not 616 bytes, or a field has an impossible value.</exception>
        public static OriginalLevelHeader Read(ReadOnlySpan<byte> hdr, string sourceName)
        {
            var reader = new LittleEndianReader(hdr, sourceName);
            if (hdr.Length != OriginalLevelHeader.FileBytes)
            {
                throw reader.Error("a level header has " + OriginalLevelHeader.FileBytes + " bytes, this one " + hdr.Length);
            }

            OriginalAvailability availability = OriginalAvailability.Read(ref reader);
            string name = reader.ReadFixedText(NameBytes);
            int tribeCountOffset = reader.Position;
            byte tribeCount = reader.ReadByte();
            if (tribeCount > OriginalLevelHeader.TribeSlots)
            {
                throw reader.ErrorAt(tribeCountOffset, "a level has at most " + OriginalLevelHeader.TribeSlots + " tribes, this one " + tribeCount);
            }

            byte[] scripts = reader.ReadBytes(OriginalLevelHeader.TribeSlots - 1).ToArray();
            byte[] alliances = reader.ReadBytes(OriginalLevelHeader.TribeSlots).ToArray();
            byte landscape = reader.ReadByte();
            byte objectBank = reader.ReadByte();
            var flags = (OriginalLevelFlags)reader.ReadByte();
            byte padding = reader.ReadByte();
            var markers = new ushort[OriginalLevelHeader.MarkerCount];
            for (int i = 0; i < markers.Length; i++)
            {
                markers[i] = reader.ReadUInt16();
            }

            var camera = new OriginalMapPos(reader.ReadUInt16());
            ushort cameraAngle = reader.ReadUInt16();
            reader.ExpectEnd();

            return new OriginalLevelHeader(availability, name, tribeCount, scripts, alliances, landscape, objectBank, flags,
                padding, markers, camera, cameraAngle);
        }
    }
}
