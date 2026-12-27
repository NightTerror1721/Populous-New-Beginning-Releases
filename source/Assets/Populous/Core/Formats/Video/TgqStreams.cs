using System.Collections.Generic;

namespace Populous.Formats.Video
{
    /// <summary>A <c>.TGQ</c> file taken apart by <see cref="TgqReader.Split"/>: every part is still a run of the file's own chunks.</summary>
    public sealed class TgqStreams
    {
        internal TgqStreams(byte[] pictures, IReadOnlyList<byte[]> voices)
        {
            Pictures = pictures;
            Voices = voices;
        }

        /// <summary>The <c>pIQT</c> chunks, one per picture.</summary>
        public byte[] Pictures { get; }

        /// <summary>The sound chunks of each voice track.</summary>
        public IReadOnlyList<byte[]> Voices { get; }
    }
}
