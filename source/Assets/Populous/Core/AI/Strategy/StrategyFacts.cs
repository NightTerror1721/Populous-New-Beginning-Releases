using Populous.Core.Serialization;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// What the strategist scores goals on (design part StrategyFacts), built each strategist period. Percent facts are
    /// 0-100; counts are plain.
    /// </summary>
    public struct StrategyFacts
    {
        /// <summary>Chance our army wins against the strongest known enemy army (Valuation.WinPercent; 50 when neither has one).</summary>
        public int Advantage;

        /// <summary>Worst noticed threat severity, 0-100.</summary>
        public int Threat;

        /// <summary>Own people.</summary>
        public int People;

        /// <summary>Own trained soldiers (not braves, not the shaman).</summary>
        public int Soldiers;

        /// <summary>Share of the training buildings the tribe can have but has none of, 0-100.</summary>
        public int TechGap;

        /// <summary>Wild people on the map.</summary>
        public int Wild;

        /// <summary>True if the tribe can convert (a preacher or a wild-conversion spell it has or can get).</summary>
        public bool CanConvert;

        /// <summary>True if some enemy base is known and reachable by some route mode.</summary>
        public bool HasTarget;

        /// <summary>True when the cheapest route to a hostile base is a land bridge (a chain of them included).</summary>
        public bool BridgeRoute;

        /// <summary>True while the tribe sleeps (an awakening is pending): no Attack or Harass.</summary>
        public bool Dormant;

        /// <summary>True while attacks are held (<c>holdAttacksUntil</c>).</summary>
        public bool AttacksHeld;

        /// <summary>Own people's power as a percent of the strongest hostile tribe's known people (1000 when none is known).</summary>
        public int StrengthPercent;

        /// <summary>True once <see cref="StrengthPercent"/> has stayed under the give-up threshold for giveUpTicks, or the tribe surrendered.</summary>
        public bool Beaten;

        /// <summary>The highest grudge 0-100.</summary>
        public int Grudge;

        /// <summary>A reaction to an attack running now.</summary>
        public AttackReaction Reaction;

        /// <summary>True while <see cref="Reaction"/> is running.</summary>
        public bool Reacting;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Advantage);
            writer.Add(Threat);
            writer.Add(People);
            writer.Add(Soldiers);
            writer.Add(TechGap);
            writer.Add(Wild);
            writer.Add(CanConvert);
            writer.Add(HasTarget);
            writer.Add(BridgeRoute);
            writer.Add(Dormant);
            writer.Add(AttacksHeld);
            writer.Add(StrengthPercent);
            writer.Add(Beaten);
            writer.Add(Grudge);
            writer.Add((byte)Reaction);
            writer.Add(Reacting);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Advantage = reader.ReadInt();
            Threat = reader.ReadInt();
            People = reader.ReadInt();
            Soldiers = reader.ReadInt();
            TechGap = reader.ReadInt();
            Wild = reader.ReadInt();
            CanConvert = reader.ReadBool();
            HasTarget = reader.ReadBool();
            BridgeRoute = reader.ReadBool();
            Dormant = reader.ReadBool();
            AttacksHeld = reader.ReadBool();
            StrengthPercent = reader.ReadInt();
            Beaten = reader.ReadBool();
            Grudge = reader.ReadInt();
            Reaction = (Populous.AI.Strategy.AttackReaction)reader.ReadByte();
            Reacting = reader.ReadBool();
        }
    }
}
