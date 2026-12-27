namespace Populous.Formats.Levels
{
    public readonly struct OriginalDiscovery
    {
        /// <summary>General model of a discovery.</summary>
        public const byte Model = 2;

        /// <summary>Reads the discovery fields of <paramref name="record"/>.</summary>
        public OriginalDiscovery(in OriginalObject record)
        {
            RewardType = (OriginalObjectType)record.Byte(7);
            RewardModel = record.Byte(8);
            Availability = record.Byte(9);
            TriggerMode = record.Byte(10);
            Mana = unchecked((uint)record.Int32(11));
        }

        /// <summary>+7: what it gives: <see cref="OriginalObjectType.Building"/>, <see cref="OriginalObjectType.General"/> (mana) or <see cref="OriginalObjectType.Spell"/>.</summary>
        public OriginalObjectType RewardType { get; }

        /// <summary>+8: building or spell model.</summary>
        public byte RewardModel { get; }

        /// <summary>+9: 1 permanent, 2 this level, 3 once.</summary>
        public byte Availability { get; }

        /// <summary>+10: 0 normal, 1 immediate.</summary>
        public byte TriggerMode { get; }

        /// <summary>+11: mana amount.</summary>
        public uint Mana { get; }
    }
}
