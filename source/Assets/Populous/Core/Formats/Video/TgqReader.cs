using System;
using System.Collections.Generic;
using System.IO;
using Populous.Formats.Binary;

namespace Populous.Formats.Video
{
    /// <summary>
    /// Reads the original's videos, <c>Fmv/*.TGQ</c>: chunks of a tag and a size, <c>pIQT</c> for a picture and <c>SCHl</c>,
    /// <c>SCCl</c>, <c>SCDl</c>, <c>SCEl</c> for the sound. With more than one voice track, the sound chunks of each kind take
    /// turns.
    /// </summary>
    public static class TgqReader
    {
        internal const uint PictureTag = 0x54514970; // "pIQT"
        internal const uint SoundHeaderTag = 0x6C484353; // "SCHl"
        internal const uint SoundCountTag = 0x6C434353; // "SCCl"
        internal const uint SoundDataTag = 0x6C444353; // "SCDl"
        internal const uint SoundEndTag = 0x6C454353; // "SCEl"
        internal const int ChunkHeader = 8;

        /// <summary>Takes a file apart into its pictures and its voice tracks, as many as it has sound headers.</summary>
        /// <exception cref="OriginalFormatException">The file is damaged, or has no picture or no sound.</exception>
        public static TgqStreams Split(byte[] file, string sourceName)
        {
            List<TgqChunk> chunks = Chunks(file, sourceName);
            int tracks = Count(chunks, SoundHeaderTag);
            if (tracks == 0 || Count(chunks, PictureTag) == 0)
            {
                throw new OriginalFormatException(sourceName, 0, "no pictures or no sound");
            }

            var pictures = new MemoryStream();
            var voices = new MemoryStream[tracks];
            for (int i = 0; i < tracks; i++)
            {
                voices[i] = new MemoryStream();
            }

            var seen = new Dictionary<uint, int>();
            foreach (TgqChunk chunk in chunks)
            {
                MemoryStream part = pictures;
                if (chunk.Tag != PictureTag)
                {
                    seen.TryGetValue(chunk.Tag, out int turn);
                    seen[chunk.Tag] = turn + 1;
                    part = voices[turn % tracks];
                }

                part.Write(file, chunk.Offset, chunk.Size);
            }

            return new TgqStreams(pictures.ToArray(), Array.ConvertAll(voices, v => v.ToArray()));
        }

        /// <summary>The chunks of a file or of one of its parts, in order.</summary>
        /// <exception cref="OriginalFormatException">One has an unknown tag or goes past the end.</exception>
        internal static List<TgqChunk> Chunks(byte[] file, string sourceName)
        {
            var chunks = new List<TgqChunk>();
            var reader = new LittleEndianReader(file ?? throw new ArgumentNullException(nameof(file)), sourceName);
            while (reader.Remaining > 0)
            {
                int offset = reader.Position;
                uint tag = reader.ReadUInt32();
                int size = reader.ReadInt32();
                if (tag != PictureTag && tag != SoundHeaderTag && tag != SoundCountTag && tag != SoundDataTag && tag != SoundEndTag)
                {
                    throw reader.ErrorAt(offset, "unknown chunk 0x" + tag.ToString("X8", System.Globalization.CultureInfo.InvariantCulture));
                }

                if (size < ChunkHeader || size > file.Length - offset)
                {
                    throw reader.ErrorAt(offset, "chunk of " + size + " bytes");
                }

                reader.Seek(offset + size);
                chunks.Add(new TgqChunk(tag, offset, size));
            }

            return chunks;
        }

        private static int Count(List<TgqChunk> chunks, uint tag)
        {
            int count = 0;
            foreach (TgqChunk chunk in chunks)
            {
                if (chunk.Tag == tag)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
