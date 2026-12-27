using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Tribes
{
    /// <summary>One pillar slot of a reincarnation site (the original scenery 12 <c>RS_PILLAR</c>).</summary>
    public struct SitePillar : IStateHashable
    {
        /// <summary>The pillar scenery, or none.</summary>
        public EntityId Scenery;

        /// <summary>What it does.</summary>
        public SitePillarState State;

        /// <summary>Turns left in <see cref="SitePillarState.Rising"/> or <see cref="SitePillarState.Sinking"/>.</summary>
        public int Turns;

        /// <summary>Its height over the ground (negative while under it).</summary>
        public int Offset;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Scenery.Raw);
            hasher.Add((int)State);
            hasher.Add(Turns);
            hasher.Add(Offset);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Scenery);
            writer.Add((byte)State);
            writer.Add(Turns);
            writer.Add(Offset);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Scenery = reader.ReadEntityId();
            State = (Populous.Simulation.Tribes.SitePillarState)reader.ReadByte();
            Turns = reader.ReadInt();
            Offset = reader.ReadInt();
        }
    }
}
