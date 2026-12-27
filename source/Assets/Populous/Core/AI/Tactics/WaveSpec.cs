using Populous.Core.Serialization;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// How the wave a tactic asks for is made (read by Military when it launches): timing, size, braves and spells. Values
    /// below 0 keep Military's own rule.
    /// </summary>
    public struct WaveSpec
    {
        /// <summary>The run slot that asked (for <see cref="TacticsModule.WaveLaunched"/>).</summary>
        public int Run;

        /// <summary>The tactic that asked.</summary>
        public TacticId Tactic;

        /// <summary>Leaves without waiting for <c>firstAttackAfter</c> or the wave interval.</summary>
        public bool Now;

        /// <summary>
        /// A raid: like <see cref="Now"/>, and it does not restart the wave interval nor count as a wave for its escalation;
        /// its tactic paces it (start time, cooldown).
        /// </summary>
        public bool Small;

        /// <summary>Fewest people (with <c>bandSizeMin</c>, the larger wins).</summary>
        public int MinCount;

        /// <summary>Most people (−1 = the wave cap).</summary>
        public int MaxCount;

        /// <summary>Share of braves in percent (−1 = <c>braveShare</c>).</summary>
        public int BraveShare;

        /// <summary>Braves fill the band up to <c>bandSizeMin</c> while soldiers are few.</summary>
        public bool FillBraves;

        /// <summary>Braves at work are taken too (unclaimed ones), not only idle ones.</summary>
        public bool WorkingBraves;

        /// <summary>Which known building of the enemy the wave goes for.</summary>
        public WaveTarget Target;

        /// <summary>The <c>UnitRole</c> taken first for the band (−1 = none): the rest fills up with the other wave roles.</summary>
        public int PreferRole;

        /// <summary>The wave leaves only with an opener planned (siege magic).</summary>
        public bool NeedsOpener;

        /// <summary>The <c>UnitRole</c> left out of the band (−1 = none): preacher-infiltration leaves preachable firewarriors home.</summary>
        public int SkipRole;

        /// <summary>The wave leaves only with a release spell (angel of death, ghost army) in its spell plan.</summary>
        public bool NeedsRelease;

        /// <summary>The wave gets a spell plan (shaman, opener, support); false = troops only.</summary>
        public bool Spells;

        /// <summary>A spec that changes nothing.</summary>
        public static WaveSpec Default(int run, TacticId tactic) =>
            new WaveSpec { Run = run, Tactic = tactic, MaxCount = -1, BraveShare = -1, PreferRole = -1, SkipRole = -1, Spells = true };

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Run);
            writer.Add((byte)Tactic);
            writer.Add(Now);
            writer.Add(Small);
            writer.Add(MinCount);
            writer.Add(MaxCount);
            writer.Add(BraveShare);
            writer.Add(FillBraves);
            writer.Add(WorkingBraves);
            writer.Add((byte)Target);
            writer.Add(PreferRole);
            writer.Add(NeedsOpener);
            writer.Add(SkipRole);
            writer.Add(NeedsRelease);
            writer.Add(Spells);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Run = reader.ReadInt();
            Tactic = (Populous.AI.Tactics.TacticId)reader.ReadByte();
            Now = reader.ReadBool();
            Small = reader.ReadBool();
            MinCount = reader.ReadInt();
            MaxCount = reader.ReadInt();
            BraveShare = reader.ReadInt();
            FillBraves = reader.ReadBool();
            WorkingBraves = reader.ReadBool();
            Target = (Populous.AI.Tactics.WaveTarget)reader.ReadByte();
            PreferRole = reader.ReadInt();
            NeedsOpener = reader.ReadBool();
            SkipRole = reader.ReadInt();
            NeedsRelease = reader.ReadBool();
            Spells = reader.ReadBool();
        }
    }
}
