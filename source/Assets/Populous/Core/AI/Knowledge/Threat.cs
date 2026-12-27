using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// One danger to a tribe right now (plan F15.3, design module <c>threats</c>, part Threat): who, where, how strong, what it
    /// can reach, its expected loss priced by <see cref="Valuation"/>, severity 0-100 and urgency.
    /// </summary>
    public struct Threat
    {
        /// <summary>What kind of danger.</summary>
        public ThreatKind Kind;

        /// <summary>The enemy tribe (neutral when unknown: a hazard).</summary>
        public TribeId Source;

        /// <summary>Where it is (centre of its attackers or events).</summary>
        public WorldCoord Centre;

        /// <summary>The attackers' summed numbers (a shaman's spells included).</summary>
        public GroupPower Attackers;

        /// <summary>Own defence within reach.</summary>
        public GroupPower Defenders;

        /// <summary>Whether an enemy shaman is part of it.</summary>
        public bool WithShaman;

        /// <summary>Value of own assets within reach (ME).</summary>
        public long AtStake;

        /// <summary>Percent chance the attackers win locally.</summary>
        public int WinPercent;

        /// <summary>Expected loss (ME): at stake × win chance + the kind's own loss.</summary>
        public long ExpectedLoss;

        /// <summary>0-100: expected loss against the tribe's worth (with the kind floors).</summary>
        public int Severity;

        /// <summary>Severity discounted by the time to impact: Defence answers the most urgent first.</summary>
        public int Urgency;

        /// <summary>Seconds until the attackers reach the nearest own asset (0 = already there).</summary>
        public int TimeToImpactSeconds;

        /// <summary>When it appeared.</summary>
        public long FirstTick;

        /// <summary>When its attackers or events were last seen.</summary>
        public long LastTick;

        /// <summary>Whether the AI has noticed it (<c>reactionDelay</c> after it appeared).</summary>
        public bool Noticed;

        /// <summary>Whether any of its attackers or events is on the tribe's territory (land within <c>territoryCells</c> of an own building).</summary>
        public bool InTerritory;

        /// <summary>Whether its centre is in the warning ring (within <c>territoryCells + warnCells</c> of an own building).</summary>
        public bool Warned;

        /// <summary>Enemy buildings (plans included) of its tribe standing on the territory.</summary>
        public int Intruders;

        /// <summary>The answer its severity calls for.</summary>
        public readonly ThreatBand Band =>
            Severity >= 80 ? ThreatBand.CallToArms : Severity >= 50 ? ThreatBand.AllMilitary : Severity >= 20 ? ThreatBand.Local : ThreatBand.Watch;

        /// <summary>Hashes it.</summary>
        public readonly void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Kind);
            hasher.Add(Source.Raw);
            hasher.Add(Centre.RawX);
            hasher.Add(Centre.RawZ);
            Attackers.AppendTo(ref hasher);
            Defenders.AppendTo(ref hasher);
            hasher.Add(WithShaman);
            hasher.Add(AtStake);
            hasher.Add(WinPercent);
            hasher.Add(ExpectedLoss);
            hasher.Add(Severity);
            hasher.Add(Urgency);
            hasher.Add(TimeToImpactSeconds);
            hasher.Add(FirstTick);
            hasher.Add(LastTick);
            hasher.Add(Noticed);
            hasher.Add(InTerritory);
            hasher.Add(Warned);
            hasher.Add(Intruders);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Kind);
            writer.Add(Source);
            writer.Add(Centre);
            Attackers.WriteState(writer);
            Defenders.WriteState(writer);
            writer.Add(WithShaman);
            writer.Add(AtStake);
            writer.Add(WinPercent);
            writer.Add(ExpectedLoss);
            writer.Add(Severity);
            writer.Add(Urgency);
            writer.Add(TimeToImpactSeconds);
            writer.Add(FirstTick);
            writer.Add(LastTick);
            writer.Add(Noticed);
            writer.Add(InTerritory);
            writer.Add(Warned);
            writer.Add(Intruders);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote (AI layout <paramref name="version"/>: before 4 without territory, warning, intruders).</summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            Kind = (Populous.AI.Knowledge.ThreatKind)reader.ReadByte();
            Source = reader.ReadTribeId();
            Centre = reader.ReadWorldCoord();
            Attackers.ReadState(reader);
            Defenders.ReadState(reader);
            WithShaman = reader.ReadBool();
            AtStake = reader.ReadLong();
            WinPercent = reader.ReadInt();
            ExpectedLoss = reader.ReadLong();
            Severity = reader.ReadInt();
            Urgency = reader.ReadInt();
            TimeToImpactSeconds = reader.ReadInt();
            FirstTick = reader.ReadLong();
            LastTick = reader.ReadLong();
            Noticed = reader.ReadBool();
            if (version >= 4)
            {
                InTerritory = reader.ReadBool();
                Warned = reader.ReadBool();
                Intruders = reader.ReadInt();
            }
            else
            {
                InTerritory = false;
                Warned = false;
                Intruders = 0;
            }
        }
    }
}
