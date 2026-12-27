namespace Populous.Formats.Audio
{
    /// <summary>One sample of an original <c>.sdt</c> bank.</summary>
    public readonly struct SoundBankEntry
    {
        /// <summary>
        /// Header flag: interleaved stereo (ambient beds, <c>discosky</c>, <c>discoend</c>, drones and drums; the 1.5's loose WAVs of
        /// the same data are 2-channel). Read as a loop flag until 2026-12-05: those played an octave low with a ~11 kHz whine.
        /// </summary>
        public const byte StereoFlag = 0x01;

        /// <summary>Header flag: the data is MPEG-2 Layer II, not PCM (the drones).</summary>
        public const byte MpegFlag = 0x20;

        /// <summary>Header flag: no data of its own, it plays the next entry's (first entry of each drum bank).</summary>
        public const byte AliasFlag = 0x80;

        /// <summary>An entry.</summary>
        public SoundBankEntry(int index, string name, int dataOffset, int length, int rate, int bits, byte flags, int loopStart, int loopEnd)
        {
            Index = index;
            Name = name;
            DataOffset = dataOffset;
            Length = length;
            Rate = rate;
            Bits = bits;
            Flags = flags;
            LoopStart = loopStart;
            LoopEnd = loopEnd;
        }

        /// <summary>0-based position in the bank (the original's sound table counts from 1).</summary>
        public int Index { get; }

        /// <summary>Name, up to 15 characters (bytes after its NUL are junk and dropped).</summary>
        public string Name { get; }

        /// <summary>File offset of the PCM data (−1 for an alias).</summary>
        public int DataOffset { get; }

        /// <summary>Data length in bytes (an alias counts it but stores nothing).</summary>
        public int Length { get; }

        /// <summary>Sample rate, Hz.</summary>
        public int Rate { get; }

        /// <summary>Bits per sample (16).</summary>
        public int Bits { get; }

        /// <summary>Header flags (<see cref="StereoFlag"/>, <see cref="AliasFlag"/>, …).</summary>
        public byte Flags { get; }

        /// <summary>Loop start, bytes from the data start (0 with <see cref="LoopEnd"/> 0 = no loop points).</summary>
        public int LoopStart { get; }

        /// <summary>Loop end, bytes.</summary>
        public int LoopEnd { get; }

        /// <summary>True for an alias entry.</summary>
        public bool IsAlias => (Flags & AliasFlag) != 0;

        /// <summary>True for MPEG-2 Layer II data.</summary>
        public bool IsMpeg => (Flags & MpegFlag) != 0;

        /// <summary>True for interleaved stereo data.</summary>
        public bool IsStereo => (Flags & StereoFlag) != 0;

        /// <summary>1 or 2.</summary>
        public int Channels => IsStereo ? 2 : 1;

        /// <summary>True when the header has loop points.</summary>
        public bool HasLoopPoints => LoopEnd > LoopStart;
    }
}
