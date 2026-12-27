using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A fight (plan F11.3, D1): a record, not an entity (the original's invisible pre-fight and fight "internal things", models 9
    /// and 8). Its fighters live in <see cref="FightStore"/>'s slots. Written only by <see cref="FightStore"/> on behalf of
    /// <see cref="FightStarter"/> and <see cref="FightSystem"/>. Hashed.
    /// </summary>
    public struct Fight : IStateHashable
    {
        /// <summary>True while the record is in use.</summary>
        public bool Active;

        /// <summary>Forming, engaged or ended.</summary>
        public FightPhase Status;

        /// <summary>How the pre-fight started.</summary>
        public FightStartMode Mode;

        /// <summary>The two tribes that fight: side A the attacker's, side B the target's.</summary>
        public TribeId SideA;

        /// <inheritdoc cref="SideA"/>
        public TribeId SideB;

        /// <summary>Fighters in its slots.</summary>
        public byte Count;

        /// <summary>The anchor's spot: the centre of the ring (the original the fight thing's position).</summary>
        public WorldCoord Centre;

        /// <summary>The ring's angle, steps of 2,048.</summary>
        public int Angle;

        /// <summary>Turns since it was created.</summary>
        public int AgeTurns;

        /// <summary>Pre-fight: turns left before it gives up (40).</summary>
        public short FormTimer;

        /// <summary>Its own random stream (plan D4).</summary>
        public uint Rng;

        /// <summary>Running number of the fight in the match (seeds its stream; events name it).</summary>
        public int Serial;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Status | ((int)Mode << 8) | (SideA.Raw << 16) | (SideB.Raw << 24));
            hasher.Add(Count);
            hasher.Add(Centre.RawX);
            hasher.Add(Centre.RawZ);
            hasher.Add(Angle);
            hasher.Add(AgeTurns);
            hasher.Add(FormTimer);
            hasher.Add(Rng);
            hasher.Add(Serial);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Active);
            writer.Add((byte)Status);
            writer.Add((byte)Mode);
            writer.Add(SideA);
            writer.Add(SideB);
            writer.Add(Count);
            writer.Add(Centre);
            writer.Add(Angle);
            writer.Add(AgeTurns);
            writer.Add((ushort)FormTimer);
            writer.Add(Rng);
            writer.Add(Serial);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Active = reader.ReadBool();
            Status = (Populous.Simulation.Combat.FightPhase)reader.ReadByte();
            Mode = (Populous.Simulation.Combat.FightStartMode)reader.ReadByte();
            SideA = reader.ReadTribeId();
            SideB = reader.ReadTribeId();
            Count = reader.ReadByte();
            Centre = reader.ReadWorldCoord();
            Angle = reader.ReadInt();
            AgeTurns = reader.ReadInt();
            FormTimer = (short)reader.ReadUShort();
            Rng = reader.ReadUInt();
            Serial = reader.ReadInt();
        }
    }
}
