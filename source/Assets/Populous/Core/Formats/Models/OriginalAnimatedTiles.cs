using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Record 1 is the flame of tile 92 (9 frames, one per game turn, each thing at its own frame); the others animate their
    /// tile for every object at once.
    /// </summary>
    public sealed class OriginalAnimatedTiles
    {
        /// <summary>Bytes of a record.</summary>
        public const int RecordBytes = 20;

        /// <summary>Most frames of a record.</summary>
        public const int MaxFrames = 12;

        private readonly Dictionary<int, int[]> _framesByTile;

        private OriginalAnimatedTiles(Dictionary<int, int[]> framesByTile)
        {
            _framesByTile = framesByTile;
        }

        /// <summary>Active animated tiles, in file order of their first record.</summary>
        public IReadOnlyCollection<int> Tiles => _framesByTile.Keys;

        /// <summary>The frame tiles of an animated tile (frame 0 first), or false.</summary>
        public bool TryGetFrames(int tile, out IReadOnlyList<int> frames)
        {
            bool found = _framesByTile.TryGetValue(tile, out int[] list);
            frames = list;
            return found;
        }

        /// <summary>Decodes the table; records after the first end marker are ignored.</summary>
        /// <exception cref="OriginalFormatException">Not a whole number of records, or a frame count above 12.</exception>
        public static OriginalAnimatedTiles Read(ReadOnlySpan<byte> file, string sourceName)
        {
            if (file.Length % RecordBytes != 0)
            {
                throw new OriginalFormatException(sourceName, file.Length, "ANIBL is a list of " + RecordBytes + "-byte records, got " + file.Length + " bytes");
            }

            var frames = new Dictionary<int, int[]>();
            for (int record = 0; record < file.Length / RecordBytes; record++)
            {
                var reader = new LittleEndianReader(file.Slice(record * RecordBytes, RecordBytes), sourceName);
                reader.Skip(4);
                ReadOnlySpan<byte> list = reader.ReadBytes(MaxFrames);
                int tile = reader.ReadByte();
                int count = reader.ReadByte();
                reader.Skip(1);
                bool end = (reader.ReadByte() & 1) != 0;
                if (end)
                {
                    break;
                }

                if (count > MaxFrames)
                {
                    throw new OriginalFormatException(sourceName, (record * RecordBytes) + 0x11, "record " + record + " has " + count + " frames");
                }

                if (count == 0 || frames.ContainsKey(tile))
                {
                    continue;
                }

                var tiles = new int[count];
                for (int i = 0; i < count; i++)
                {
                    tiles[i] = list[i];
                }

                frames[tile] = tiles;
            }

            return new OriginalAnimatedTiles(frames);
        }
    }
}
