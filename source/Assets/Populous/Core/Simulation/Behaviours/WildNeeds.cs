using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// Hunger and thirst of a wild person: each drops by 1 every few turns, food or water is looked for at 0. Two wild-only
    /// fields, not a general needs system. Hashed with the unit.
    /// </summary>
    public struct WildNeeds : IStateHashable
    {
        /// <summary>Turns × 4 left before it looks for food.</summary>
        public byte Hunger;

        /// <summary>Turns × 4 left before it looks for water.</summary>
        public byte Thirst;

        /// <summary>False until the first roam turn rolled the start values (max/2 + rand(max/2)).</summary>
        public bool Rolled;

        /// <summary>
        /// Placed by the level: its first roam starts with a stand, not a walk. Cleared when the roam starts.
        /// </summary>
        public bool StandFirst;

        /// <summary>The last food / water search was refused by the tick's budget: try again next turn (D20).</summary>
        public bool RetrySearch;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) =>
            hasher.Add(Hunger | (Thirst << 8) | (IntMath.Bit(Rolled) << 16) | (IntMath.Bit(StandFirst) << 17) | (IntMath.Bit(RetrySearch) << 18));

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Hunger);
            writer.Add(Thirst);
            writer.Add(Rolled);
            writer.Add(StandFirst);
            writer.Add(RetrySearch);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Hunger = reader.ReadByte();
            Thirst = reader.ReadByte();
            Rolled = reader.ReadBool();
            StandFirst = reader.ReadBool();
            RetrySearch = reader.ReadBool();
        }
    }
}
