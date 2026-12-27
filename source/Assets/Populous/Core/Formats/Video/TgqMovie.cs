using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Video
{
    /// <summary>The pictures and one voice track of a <c>.TGQ</c> video, still compressed. Every picture stands on its own.</summary>
    public sealed class TgqMovie
    {
        private const int DefaultPictureRate = 25;
        private const int MaxSide = 4096;

        private readonly byte[] _pictures;
        private readonly List<TgqChunk> _frames;

        /// <summary>A video of the parts <see cref="TgqReader.Split"/> gives.</summary>
        /// <exception cref="OriginalFormatException">Either is damaged.</exception>
        public TgqMovie(byte[] pictures, byte[] voice, string sourceName)
        {
            _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
            _frames = TgqReader.Chunks(pictures, sourceName);
            Voice = new TgqVoice(voice, sourceName);
            if (_frames.Count == 0)
            {
                throw new OriginalFormatException(sourceName, 0, "no pictures");
            }

            var reader = new LittleEndianReader(Picture(0), sourceName);
            Width = reader.ReadUInt16();
            Height = reader.ReadUInt16();
            if (Width == 0 || Height == 0 || Width > MaxSide || Height > MaxSide)
            {
                throw reader.ErrorAt(0, "pictures of " + Width + " x " + Height);
            }

            PictureRate = DefaultPictureRate;
            if (Voice.PictureRate > 0)
            {
                PictureRate = Voice.PictureRate;
            }
        }

        /// <summary>Pixels across.</summary>
        public int Width { get; }

        /// <summary>Pixels down.</summary>
        public int Height { get; }

        /// <summary>Pictures.</summary>
        public int PictureCount => _frames.Count;

        /// <summary>Pictures a second.</summary>
        public int PictureRate { get; }

        /// <summary>The sound.</summary>
        public TgqVoice Voice { get; }

        /// <summary>What <see cref="TgqFrameDecoder"/> reads of picture <paramref name="index"/>.</summary>
        public ReadOnlySpan<byte> Picture(int index)
        {
            TgqChunk chunk = _frames[index];
            return new ReadOnlySpan<byte>(_pictures, chunk.Offset + TgqReader.ChunkHeader, chunk.Size - TgqReader.ChunkHeader);
        }
    }
}
