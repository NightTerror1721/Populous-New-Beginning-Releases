using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Combat
{
    /// <summary>One fighter of a fight (plan F11.3): who, its step, the step's countdown and whom it strikes. Hashed with the fight.</summary>
    public struct FighterSlot : IStateHashable
    {
        /// <summary>The fighter; none once it left (the slot is compacted on the fight's next turn).</summary>
        public EntityId Unit;

        /// <summary>Its step.</summary>
        public FighterStep Step;

        /// <summary>Turns left of the step.</summary>
        public short Timer;

        /// <summary>The slot of the fighter it strikes (strikes) or faces.</summary>
        public byte Opponent;

        /// <summary>The heading toward whoever struck it last: a knock-back throws it the other way.</summary>
        public ushort HitFrom;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Unit.Raw);
            hasher.Add((int)Step | (Opponent << 8) | (Timer << 16));
            hasher.Add(HitFrom);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Unit);
            writer.Add((byte)Step);
            writer.Add((ushort)Timer);
            writer.Add(Opponent);
            writer.Add(HitFrom);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Unit = reader.ReadEntityId();
            Step = (Populous.Simulation.Combat.FighterStep)reader.ReadByte();
            Timer = (short)reader.ReadUShort();
            Opponent = reader.ReadByte();
            HitFrom = reader.ReadUShort();
        }
    }
}
