using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Video
{
    /// <summary>One voice track of a <c>.TGQ</c> video: its header (tag, length and big-endian value, one after another) and its data chunks.</summary>
    public sealed class TgqVoice
    {
        private const int DefaultRate = 22050;
        private const int MaxChunkSamples = 1 << 20;
        private const uint PatchTag = 0x5450; // "PT" and platform 0, the PC
        private const byte PictureRateTag = 0x1B;
        private const byte ChannelsTag = 0x82;
        private const byte RateTag = 0x84;
        private const byte EndTag = 0x8A;
        private const byte FirstTagWithoutValue = 0xFC;

        private readonly byte[] _file;
        private readonly string _sourceName;
        private readonly List<TgqChunk> _data = new List<TgqChunk>();

        internal TgqVoice(byte[] file, string sourceName)
        {
            _file = file ?? throw new ArgumentNullException(nameof(file));
            _sourceName = sourceName;
            Channels = 1;
            Rate = DefaultRate;
            bool header = false;
            long total = 0;
            foreach (TgqChunk chunk in TgqReader.Chunks(file, sourceName))
            {
                if (chunk.Tag == TgqReader.SoundHeaderTag)
                {
                    ReadHeader(BytesOf(chunk));
                    header = true;
                }
                else if (chunk.Tag == TgqReader.SoundDataTag)
                {
                    int samples = new LittleEndianReader(BytesOf(chunk), sourceName).ReadInt32();
                    if (samples < 0 || samples > MaxChunkSamples)
                    {
                        throw new OriginalFormatException(sourceName, chunk.Offset, "sound chunk of " + samples + " samples");
                    }

                    _data.Add(chunk);
                    total += samples;
                }
            }

            // Two channels only: every video of the original is stereo, and one channel is packed in another way.
            if (!header || Channels != EaAdpcmDecoder.Channels || Rate <= 0 || total == 0 || total > int.MaxValue / EaAdpcmDecoder.Channels)
            {
                throw new OriginalFormatException(sourceName, 0, "sound of " + Channels + " channels at " + Rate + " Hz, " + total + " samples");
            }

            SampleCount = (int)total;
        }

        /// <summary>Channels, interleaved in <see cref="Decode"/>'s samples.</summary>
        public int Channels { get; private set; }

        /// <summary>Samples of each channel a second.</summary>
        public int Rate { get; private set; }

        /// <summary>Samples of each channel.</summary>
        public int SampleCount { get; }

        /// <summary>Pictures a second, or 0 when the header does not say.</summary>
        internal int PictureRate { get; private set; }

        /// <summary>All the sound, 16-bit.</summary>
        /// <exception cref="OriginalFormatException">A chunk is shorter than its samples need.</exception>
        public short[] Decode()
        {
            var samples = new short[SampleCount * Channels];
            int done = 0;
            foreach (TgqChunk chunk in _data)
            {
                done += EaAdpcmDecoder.Decode(BytesOf(chunk), samples.AsSpan(done), _sourceName);
            }

            return samples;
        }

        private ReadOnlySpan<byte> BytesOf(TgqChunk chunk) =>
            new ReadOnlySpan<byte>(_file, chunk.Offset + TgqReader.ChunkHeader, chunk.Size - TgqReader.ChunkHeader);

        private void ReadHeader(ReadOnlySpan<byte> bytes)
        {
            var reader = new LittleEndianReader(bytes, _sourceName);
            if (reader.ReadUInt32() != PatchTag)
            {
                throw reader.ErrorAt(0, "not a sound header of the PC");
            }

            while (reader.Remaining > 0)
            {
                byte tag = reader.ReadByte();
                if (tag >= FirstTagWithoutValue)
                {
                    continue;
                }

                if (tag == EndTag)
                {
                    return;
                }

                int value = 0;
                foreach (byte b in reader.ReadBytes(reader.ReadByte()))
                {
                    value = (value << 8) | b;
                }

                switch (tag)
                {
                    case PictureRateTag:
                        PictureRate = value;
                        break;
                    case ChannelsTag:
                        Channels = value;
                        break;
                    case RateTag:
                        Rate = value;
                        break;
                }
            }
        }
    }
}
