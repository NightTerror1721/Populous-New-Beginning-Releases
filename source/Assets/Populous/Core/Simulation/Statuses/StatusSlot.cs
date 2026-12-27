using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Statuses
{
    /// <summary>One status on a unit: which, until when, from which tribe, and the owner it had before an override.</summary>
    public struct StatusSlot
    {
        /// <summary>Status index + 1 (0 = empty).</summary>
        public ushort StatusPlusOne;

        /// <summary>Turn it ends on (0 = until removed).</summary>
        public int EndTurn;

        /// <summary>Tribe that applied it.</summary>
        public TribeId Source;

        /// <summary>Owner before an owner override.</summary>
        public TribeId SavedOwner;

        /// <summary>True when the slot holds a status.</summary>
        public bool IsSet => StatusPlusOne != 0;

        /// <summary>The status.</summary>
        public DefinitionIndex Status => DefinitionIndex.FromInt(StatusPlusOne - 1);

        /// <summary>Adds the slot to a state hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((uint)StatusPlusOne | ((uint)Source.Raw << 16) | ((uint)SavedOwner.Raw << 24));
            hasher.Add(EndTurn);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(StatusPlusOne);
            writer.Add(EndTurn);
            writer.Add(Source);
            writer.Add(SavedOwner);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            StatusPlusOne = reader.ReadUShort();
            EndTurn = reader.ReadInt();
            Source = reader.ReadTribeId();
            SavedOwner = reader.ReadTribeId();
        }
    }
}
