namespace Populous.Formats.Audio
{
    public readonly struct OriginalSoundRecord
    {
        /// <summary>Bank of the fight samples.</summary>
        public const int FightBank = 3;

        /// <summary>A record.</summary>
        public OriginalSoundRecord(int id, int firstSample, int alternateFirst, int ownerFilter, int count, int alternateCount,
            int priority, int pitchJitter, int volume, int bank)
        {
            Id = id;
            FirstSample = firstSample;
            AlternateFirst = alternateFirst;
            OwnerFilter = ownerFilter;
            Count = count;
            AlternateCount = alternateCount;
            Priority = priority;
            PitchJitter = pitchJitter;
            Volume = volume;
            Bank = bank;
        }

        /// <summary>The original sound id (0 … 0xe4).</summary>
        public int Id { get; }

        /// <summary>First sample, 1-based in the bank (0 = no sample).</summary>
        public int FirstSample { get; }

        /// <summary>First sample in the alternate bank (+2).</summary>
        public int AlternateFirst { get; }

        /// <summary>The owner filter (+4, −1 any).</summary>
        public int OwnerFilter { get; }

        /// <summary>Variants (+5).</summary>
        public int Count { get; }

        /// <summary>Variants in the alternate bank (+6).</summary>
        public int AlternateCount { get; }

        /// <summary>Priority 0 … 255 (+7).</summary>
        public int Priority { get; }

        /// <summary>Pitch jitter, percent ± (+8).</summary>
        public int PitchJitter { get; }

        /// <summary>Volume 0 … 127, 128 for the message sounds.</summary>
        public int Volume { get; }

        /// <summary>Bank: 0 main, <see cref="FightBank"/> fight.</summary>
        public int Bank { get; }

        /// <summary>True when the record names samples.</summary>
        public bool HasSamples => FirstSample > 0 && Count > 0;
    }
}
