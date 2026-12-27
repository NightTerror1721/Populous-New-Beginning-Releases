using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The summed fighting numbers of a group (design module <c>valuation</c>, part Power). Its strength is
    /// (Σ dps) × (Σ health), the square law: ten warriors are much more than twice five.
    /// </summary>
    public struct GroupPower
    {
        /// <summary>Σ damage per second against people.</summary>
        public long DpsUnits;

        /// <summary>Σ damage per second against buildings.</summary>
        public long DpsBuildings;

        /// <summary>Σ health.</summary>
        public long Health;

        /// <summary>Members.</summary>
        public int Count;

        /// <summary>The group's strength against people.</summary>
        public readonly long Strength => DpsUnits * Health;

        /// <summary>Adds one member.</summary>
        public void Add(in UnitPower power)
        {
            DpsUnits += power.DpsUnits;
            DpsBuildings += power.DpsBuildings;
            Health += power.Health;
            Count++;
        }

        /// <summary>Adds a member with these numbers (a shaman's spells, a tower's garrison).</summary>
        public void Add(int dpsUnits, int dpsBuildings, int health)
        {
            DpsUnits += dpsUnits;
            DpsBuildings += dpsBuildings;
            Health += health;
            Count++;
        }

        /// <summary>Hashes the sums.</summary>
        public readonly void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(DpsUnits);
            hasher.Add(DpsBuildings);
            hasher.Add(Health);
            hasher.Add(Count);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(DpsUnits);
            writer.Add(DpsBuildings);
            writer.Add(Health);
            writer.Add(Count);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            DpsUnits = reader.ReadLong();
            DpsBuildings = reader.ReadLong();
            Health = reader.ReadLong();
            Count = reader.ReadInt();
        }
    }
}
