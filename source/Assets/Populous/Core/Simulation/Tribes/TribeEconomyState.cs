using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;

namespace Populous.Simulation.Tribes
{
    /// <summary>One tribe's numbers (plan F9.3, D12). Mana is kept; the counts are recounted every tick.</summary>
    public struct TribeEconomyState : IStateHashable
    {
        /// <summary>Mana, 0 … the rules' maximum.</summary>
        public int Mana;

        /// <summary>People of the tribe: every unit it owns but souls, weight 1 (conversions, defeat).</summary>
        public int People;

        /// <summary>
        /// The growth count: Σ <see cref="Populous.Data.Definitions.UnitDefinition.PopulationWeight"/> of the same units (no
        /// shaman, no ghosts). The housing cap and the growth bands read it.
        /// </summary>
        public int GrowthPeople;

        /// <summary>
        /// Most people the tribe may grow to whatever its housing, 0 = no limit (the 1.5's per-player MaxPopulation). Starts at
        /// the rules' <c>peoplePerTribeCap</c>; a match option or a script changes it.
        /// </summary>
        public int MaxPopulation;

        /// <summary>Σ housing of its active buildings with the housing role.</summary>
        public int Housing;

        /// <summary>Its plans and buildings under construction.</summary>
        public int PlansInProgress;

        /// <summary>Its active buildings.</summary>
        public int Buildings;

        /// <summary>True when the level has this tribe.</summary>
        public bool InPlay;

        /// <summary>True once the tribe has had people (a tribe a script fills later is not defeated before).</summary>
        public bool HadPeople;

        /// <summary>
        /// True once the tribe lost its last person: its buildings fall apart (<c>economy.damage.defeated*</c>). For good.
        /// </summary>
        public bool Defeated;

        /// <summary>
        /// True when the player switched its training mana off (the 1.5's training toggle): its training buildings take no
        /// share and give back what they hold. Off by default (training on).
        /// </summary>
        public bool TrainingOff;

        /// <summary>
        /// True once the tribe won: no tribe it is not allied with is left; its people danced (plan F11.11). For good.
        /// </summary>
        public bool Won;

        /// <summary>
        /// True once the shaman died on her last life under a level's per-tribe lives (plan F19.5.2, P7): the tribe is defeated
        /// at the next end check, its people stay as a leaderless tribe (Q14). For good.
        /// </summary>
        public bool ShamanLost;

        /// <summary>
        /// True once the tribe gave up (<see cref="GiveUpCommand"/>), for good: nobody is born in its huts, its people are
        /// converted as soon as they sit before a preacher, and those left where they cannot walk wear down at once. Its
        /// reincarnation is switched off apart (<see cref="ReincarnationSites.SetEnabled"/>).
        /// </summary>
        public bool GaveUp;

        /// <summary>
        /// How its people take vehicles by themselves, set by a script or a mod (plan F12.1.4): 0 = the rules' default, the
        /// same for every tribe (<c>vehicleRules.vehicleUse</c>), else the <c>VehicleUse</c> value + 1.
        /// </summary>
        public byte VehicleUseOverride;

        /// <summary>
        /// Wood units its gatherers and builders leave on every tree so it keeps regrowing (a felled tree is replanted only
        /// after a long wait; StrategyBible §2.3 "never fell a tree"), 0 … <see cref="MaxWoodKeep"/>; 0 = they fell it, as
        /// the original. Set by <see cref="SetWoodKeepCommand"/> (the AI by skill, a player or a script alike). Clearing a
        /// plan's footprint ignores it.
        /// </summary>
        public byte WoodKeep;

        /// <summary>Highest <see cref="WoodKeep"/> (a tree holds a few units).</summary>
        public const int MaxWoodKeep = 3;

        // GaveUp shares ShamanLost's byte in the save (0.1.2), so the world layout stays the same and older saves read it as off.
        private const int GaveUpSaveBit = 2;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Mana);
            hasher.Add(People);
            hasher.Add(GrowthPeople);
            hasher.Add(MaxPopulation);
            hasher.Add(Housing);
            hasher.Add(PlansInProgress);
            hasher.Add(Buildings);
            // Bit 0 was the removed computer flag (2026-12-07): left empty so the other flags keep their bits.
            hasher.Add((uint)((IntMath.Bit(InPlay) << 1) | (IntMath.Bit(HadPeople) << 2) | (IntMath.Bit(Defeated) << 3) | (IntMath.Bit(TrainingOff) << 4) | (IntMath.Bit(Won) << 5) | (IntMath.Bit(ShamanLost) << 6) | (IntMath.Bit(GaveUp) << 7)));
            if (VehicleUseOverride != 0)
            {
                hasher.Add(0x56555345u ^ VehicleUseOverride); // "VUSE": only when set, so older hashes stay
            }

            if (WoodKeep != 0)
            {
                hasher.Add(0x574b4550u ^ WoodKeep); // "WKEP": only when set, so older hashes stay
            }
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Mana);
            writer.Add(People);
            writer.Add(GrowthPeople);
            writer.Add(MaxPopulation);
            writer.Add(Housing);
            writer.Add(PlansInProgress);
            writer.Add(Buildings);
            writer.Add(InPlay);
            writer.Add(HadPeople);
            writer.Add(Defeated);
            writer.Add(TrainingOff);
            writer.Add(Won);
            writer.Add((byte)(IntMath.Bit(ShamanLost) | (IntMath.Bit(GaveUp) * GaveUpSaveBit)));
            writer.Add(VehicleUseOverride);
            writer.Add(WoodKeep);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Mana = reader.ReadInt();
            People = reader.ReadInt();
            GrowthPeople = reader.ReadInt();
            MaxPopulation = reader.ReadInt();
            Housing = reader.ReadInt();
            PlansInProgress = reader.ReadInt();
            Buildings = reader.ReadInt();
            InPlay = reader.ReadBool();
            HadPeople = reader.ReadBool();
            Defeated = reader.ReadBool();
            TrainingOff = reader.ReadBool();
            Won = reader.ReadBool();
            byte lost = reader.ReadByte();
            ShamanLost = (lost & 1) != 0;
            GaveUp = (lost & GaveUpSaveBit) != 0;
            VehicleUseOverride = reader.ReadByte();
            WoodKeep = Populous.Simulation.Saving.WorldLayout.Of(reader) >= Populous.Simulation.Saving.WorldLayout.WoodKeep ? reader.ReadByte() : (byte)0;
        }
    }
}
