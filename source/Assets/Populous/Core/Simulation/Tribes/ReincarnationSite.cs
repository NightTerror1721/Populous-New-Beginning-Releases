using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Tribes
{
    /// <summary>One tribe's reincarnation site.</summary>
    public struct ReincarnationSite : IStateHashable
    {
        /// <summary>True when the tribe has a site.</summary>
        public bool Active;

        /// <summary>Its centre cell.</summary>
        public CellCoord Centre;

        /// <summary>The height its area is levelled to.</summary>
        public short Height;

        /// <summary>True while its area is marked in the footprint map (a switched-off site keeps its centre, unmarked).</summary>
        public bool Marked;

        /// <summary>The wave effect levelling it now, or none (the original's bit 0 of the player's site flags).</summary>
        public EntityId Wave;

        /// <summary>True while a wave runs.</summary>
        public readonly bool Preparing => !Wave.IsNone;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Active ? 1u : 0u);
            hasher.Add(Marked ? 1u : 0u);
            hasher.Add(Centre.X);
            hasher.Add(Centre.Z);
            hasher.Add((int)Height);
            hasher.Add(Wave.Raw);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Active);
            writer.Add(Centre);
            writer.Add((ushort)Height);
            writer.Add(Marked);
            writer.Add(Wave);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Active = reader.ReadBool();
            Centre = reader.ReadCellCoord();
            Height = (short)reader.ReadUShort();
            Marked = reader.ReadBool();
            Wave = reader.ReadEntityId();
        }
    }
}
