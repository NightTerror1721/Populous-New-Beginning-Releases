using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// The 56-byte availability block at the start of <c>levl*.hdr</c> (Script4 <c>PlayerThings</c>): bit n of each mask is the
    /// model n. Mirrors the file.
    /// </summary>
    public sealed class OriginalAvailability
    {
        /// <summary>Size of the block.</summary>
        public const int Bytes = 56;

        /// <summary>Number of one-shot spell bytes.</summary>
        public const int OnceSpellSlots = 32;

        private readonly byte[] _spellsOnce;
        private readonly byte[] _unknownTail;

        /// <summary>The decoded block (arrays kept, not copied).</summary>
        public OriginalAvailability(uint spells, uint buildings, uint buildingsThisLevel, uint buildingsOnce, uint spellsNotCharging,
            byte[] spellsOnce, ushort unknown52, byte[] unknownTail)
        {
            if (spellsOnce == null || spellsOnce.Length != OnceSpellSlots)
            {
                throw new ArgumentException("one-shot spells take " + OnceSpellSlots + " bytes", nameof(spellsOnce));
            }

            if (unknownTail == null || unknownTail.Length != 2)
            {
                throw new ArgumentException("the unknown tail takes 2 bytes", nameof(unknownTail));
            }

            Spells = spells;
            Buildings = buildings;
            BuildingsThisLevel = buildingsThisLevel;
            BuildingsOnce = buildingsOnce;
            SpellsNotCharging = spellsNotCharging;
            _spellsOnce = spellsOnce;
            Unknown52 = unknown52;
            _unknownTail = unknownTail;
        }

        /// <summary>+0: spells available for good, bit = spell model.</summary>
        public uint Spells { get; }

        /// <summary>+4: buildings available for good, bit = building model.</summary>
        public uint Buildings { get; }

        /// <summary>+8: buildings available for this level only (zero in every shipped level).</summary>
        public uint BuildingsThisLevel { get; }

        /// <summary>+12: buildings that can be built once (zero in every shipped level).</summary>
        public uint BuildingsOnce { get; }

        /// <summary>+16: spells that do not need charging, bit s − 1 for spell s (set by the game at run time).</summary>
        public uint SpellsNotCharging { get; }

        /// <summary>+20: one byte per spell, low nibble = one-shot charges. The original loader clears these bytes.</summary>
        public ReadOnlySpan<byte> SpellsOnce => _spellsOnce;

        /// <summary>+52: unknown word (a discovery of kind 3 sets bits here).</summary>
        public ushort Unknown52 { get; }

        /// <summary>+54, 2 bytes: unknown.</summary>
        public ReadOnlySpan<byte> UnknownTail => _unknownTail;

        /// <summary>True when bit <paramref name="model"/> of a mask is set.</summary>
        public static bool Has(uint mask, int model) => model >= 0 && model < 32 && (mask & (1u << model)) != 0;

        internal static OriginalAvailability Read(ref LittleEndianReader reader)
        {
            uint spells = reader.ReadUInt32();
            uint buildings = reader.ReadUInt32();
            uint level = reader.ReadUInt32();
            uint once = reader.ReadUInt32();
            uint notCharging = reader.ReadUInt32();
            byte[] spellsOnce = reader.ReadBytes(OnceSpellSlots).ToArray();
            ushort unknown52 = reader.ReadUInt16();
            byte[] tail = reader.ReadBytes(2).ToArray();
            return new OriginalAvailability(spells, buildings, level, once, notCharging, spellsOnce, unknown52, tail);
        }
    }
}
