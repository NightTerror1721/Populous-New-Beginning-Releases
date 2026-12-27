using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Animations
{
    /// <summary>
    /// Reads the animation tables of people, each a plain array of records:
    /// <list type="bullet">
    /// <item><c>VSTART-0.ANI</c>: u16 first frame, u16 source (not 0 = this direction draws record <i>source</i>'s frames
    /// flipped).</item>
    /// <item><c>VFRA-0.ANI</c>: u16 first element, u8 width, u8 height, u16 unused, u16 next frame.</item>
    /// <item><c>VELE-0.ANI</c>: u16 sprite value, s16 x, s16 y, u16 flags, u16 next element.</item>
    /// </list>
    /// </summary>
    public static class PersonAnimationReader
    {
        /// <summary>Bytes of one start record.</summary>
        public const int StartRecordBytes = 4;

        /// <summary>Bytes of one frame record.</summary>
        public const int FrameRecordBytes = 8;

        /// <summary>Bytes of one element record.</summary>
        public const int ElementRecordBytes = 10;

        /// <summary>Reads and cross-checks the three tables: every index points inside its table.</summary>
        /// <exception cref="OriginalFormatException">A size is not a whole number of records, or an index points outside.</exception>
        public static OriginalAnimationTables Read(ReadOnlySpan<byte> starts, ReadOnlySpan<byte> frames,
            ReadOnlySpan<byte> elements, string sourceName)
        {
            string startName = sourceName + " (VSTART)";
            string frameName = sourceName + " (VFRA)";
            string elementName = sourceName + " (VELE)";
            CheckRecords(starts, StartRecordBytes * OriginalAnimationTables.Directions, startName);
            CheckRecords(frames, FrameRecordBytes, frameName);
            CheckRecords(elements, ElementRecordBytes, elementName);

            int elementCount = elements.Length / ElementRecordBytes;
            var elementTable = new OriginalFrameElement[elementCount];
            var reader = new LittleEndianReader(elements, elementName);
            for (int i = 0; i < elementCount; i++)
            {
                int value = reader.ReadUInt16();
                int x = reader.ReadInt16();
                int y = reader.ReadInt16();
                int flags = reader.ReadUInt16();
                int next = reader.ReadUInt16();
                if (next >= elementCount)
                {
                    throw reader.ErrorAt(i * ElementRecordBytes, "element " + i + " points to element " + next);
                }

                elementTable[i] = new OriginalFrameElement(value, x, y, flags, next);
            }

            int frameCount = frames.Length / FrameRecordBytes;
            var firstElement = new ushort[frameCount];
            var nextFrame = new ushort[frameCount];
            reader = new LittleEndianReader(frames, frameName);
            for (int i = 0; i < frameCount; i++)
            {
                firstElement[i] = reader.ReadUInt16();
                reader.Skip(4);
                nextFrame[i] = reader.ReadUInt16();
                if (firstElement[i] >= elementCount || nextFrame[i] >= frameCount)
                {
                    throw reader.ErrorAt(i * FrameRecordBytes, "frame " + i + " points outside the tables");
                }
            }

            int startCount = starts.Length / StartRecordBytes;
            var startFrame = new ushort[startCount];
            var mirrored = new bool[startCount];
            reader = new LittleEndianReader(starts, startName);
            for (int i = 0; i < startCount; i++)
            {
                startFrame[i] = reader.ReadUInt16();
                mirrored[i] = reader.ReadUInt16() != 0;
                if (startFrame[i] >= frameCount)
                {
                    throw reader.ErrorAt(i * StartRecordBytes, "start " + i + " points to frame " + startFrame[i]);
                }
            }

            return new OriginalAnimationTables(startFrame, mirrored, firstElement, nextFrame, elementTable);
        }

        private static void CheckRecords(ReadOnlySpan<byte> file, int recordBytes, string sourceName)
        {
            if (file.Length == 0 || file.Length % recordBytes != 0)
            {
                throw new OriginalFormatException(sourceName, 0,
                    file.Length + " bytes is not a whole number of " + recordBytes + "-byte records");
            }
        }
    }
}
