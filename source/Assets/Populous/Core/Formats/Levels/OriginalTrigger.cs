namespace Populous.Formats.Levels
{
    public readonly struct OriginalTrigger
    {
        /// <summary>General model of a trigger.</summary>
        public const byte Model = 6;

        /// <summary>Number of object links of a trigger.</summary>
        public const int LinkCount = 10;

        private readonly OriginalObject _record;

        /// <summary>Reads the trigger fields of <paramref name="record"/>.</summary>
        public OriginalTrigger(in OriginalObject record)
        {
            _record = record;
            Kind = record.Byte(7);
            CellRadius = record.Byte(8);
            RandomValue = record.Byte(9);
            Occurrences = record.Byte(10);
            Unknown11 = record.UInt16(11);
            PrayTime = unchecked((short)record.UInt16(33));
            StartInactive = record.Byte(35) != 0;
            CreatePlayerOwned = record.Byte(36) != 0;
            ReactivationTime = unchecked((short)record.UInt16(37));
        }

        /// <summary>+7: 0 proximity, 1 timed, 2 player death, 3 shaman proximity, 4 library, 5 shaman angel of death.</summary>
        public byte Kind { get; }

        /// <summary>+8: radius in cells.</summary>
        public byte CellRadius { get; }

        /// <summary>+9: random value (always 0 in the shipped levels).</summary>
        public byte RandomValue { get; }

        /// <summary>+10: number of occurrences (255 seen).</summary>
        public byte Occurrences { get; }

        /// <summary>+11: unknown, 1 … 31 seen; probably the inactive time.</summary>
        public ushort Unknown11 { get; }

        /// <summary>+33: pray time.</summary>
        public short PrayTime { get; }

        /// <summary>+35: starts inactive.</summary>
        public bool StartInactive { get; }

        /// <summary>+36: what it creates belongs to the player who fired it.</summary>
        public bool CreatePlayerOwned { get; }

        /// <summary>+37: reactivation time; 0 = the game's default.</summary>
        public short ReactivationTime { get; }

        /// <summary>Link <paramref name="index"/> (0 … 9): record number of a controlled object (1-based), 0 = empty.</summary>
        public ushort Link(int index) => _record.UInt16(13 + (2 * index));
    }
}
