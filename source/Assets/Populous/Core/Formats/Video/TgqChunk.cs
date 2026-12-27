namespace Populous.Formats.Video
{
    /// <summary>Where a chunk of a <c>.TGQ</c> file is; the offset and the size take in its tag and its size.</summary>
    internal readonly struct TgqChunk
    {
        public TgqChunk(uint tag, int offset, int size)
        {
            Tag = tag;
            Offset = offset;
            Size = size;
        }

        /// <summary>Its four letters, as a little-endian number.</summary>
        public uint Tag { get; }

        /// <summary>Where it starts.</summary>
        public int Offset { get; }

        /// <summary>All its bytes.</summary>
        public int Size { get; }
    }
}
