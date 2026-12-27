using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Video
{
    /// <summary>
    /// Decodes a stereo chunk of the EA ADPCM sound of a <c>.TGQ</c> video: blocks of 28 samples of 4 bits a channel, each the
    /// error of a guess made from the two before it.
    /// </summary>
    public static class EaAdpcmDecoder
    {
        /// <summary>The only number of channels it reads.</summary>
        public const int Channels = 2;

        private const int BlockSamples = 28;
        private const int Filters = 4;
        private const int SmallestShift = 8;

        // How much of the last sample and of the one before go into the guess, in 1/256.
        private static readonly int[] LastWeights = { 0, 240, 460, 392 };
        private static readonly int[] BeforeWeights = { 0, 0, -208, -220 };

        /// <summary>Writes the chunk's samples, interleaved, at the start of <paramref name="into"/>, and gives how many (both channels).</summary>
        /// <exception cref="OriginalFormatException">The chunk is shorter than its samples need.</exception>
        /// <exception cref="ArgumentException"><paramref name="into"/> is too small.</exception>
        public static int Decode(ReadOnlySpan<byte> chunk, Span<short> into, string sourceName)
        {
            var reader = new LittleEndianReader(chunk, sourceName);
            int count = reader.ReadInt32();
            if (count < 0 || count > into.Length / Channels)
            {
                throw new ArgumentException("no room for " + count + " samples", nameof(into));
            }

            // A chunk says the two samples before it: it can be decoded alone.
            int left = reader.ReadInt16();
            int leftBefore = reader.ReadInt16();
            int right = reader.ReadInt16();
            int rightBefore = reader.ReadInt16();
            int written = 0;
            for (int done = 0; done < count; done += BlockSamples)
            {
                int filters = reader.ReadByte();
                int shifts = reader.ReadByte();
                int leftFilter = FilterOf(filters >> 4, reader);
                int rightFilter = FilterOf(filters & 15, reader);
                int leftShift = (shifts >> 4) + SmallestShift;
                int rightShift = (shifts & 15) + SmallestShift;
                foreach (byte pair in reader.ReadBytes(Math.Min(BlockSamples, count - done)))
                {
                    int sample = Next(pair >> 4, leftShift, leftFilter, left, leftBefore);
                    leftBefore = left;
                    left = sample;
                    into[written++] = (short)sample;
                    sample = Next(pair & 15, rightShift, rightFilter, right, rightBefore);
                    rightBefore = right;
                    right = sample;
                    into[written++] = (short)sample;
                }
            }

            return written;
        }

        private static int FilterOf(int index, in LittleEndianReader reader) =>
            index < Filters ? index : throw new OriginalFormatException(reader.SourceName, reader.Position, "sound filter " + index);

        private static int Next(int error, int shift, int filter, int last, int before)
        {
            int guess = (last * LastWeights[filter]) + (before * BeforeWeights[filter]);
            int sample = (((error << 28) >> shift) + guess + 128) >> 8;
            return Math.Max(short.MinValue, Math.Min(short.MaxValue, sample));
        }
    }
}
