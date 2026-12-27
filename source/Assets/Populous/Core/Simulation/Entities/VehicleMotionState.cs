using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>The vehicle-only part of a vehicle's state (plan F7, D27, D28); F7.12 drives it.</summary>
    public struct VehicleMotionState : IStateHashable
    {
        /// <summary>Current motion.</summary>
        public VehicleMotion Motion;

        /// <summary>Step inside the motion (settle slide, alignment).</summary>
        public byte SubState;

        /// <summary>Ticks left in the current step.</summary>
        public ushort Timer;

        /// <summary>Ticks to the next idle check.</summary>
        public ushort IdleCheck;

        /// <summary>Ticks to the next shore alignment.</summary>
        public ushort AlignTimer;

        /// <summary>Pitch of a sinking vessel (its roll is the mover's <c>Roll</c>).</summary>
        public short Tilt;

        /// <summary>Where the settle slide ends.</summary>
        public WorldCoord SettlePoint;

        /// <summary>Where a drift goes.</summary>
        public WorldCoord DriftTarget;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Motion | (SubState << 8) | (Tilt << 16));
            hasher.Add(Timer | (IdleCheck << 16));
            hasher.Add((int)AlignTimer);
            hasher.Add(SettlePoint.RawX);
            hasher.Add(SettlePoint.RawZ);
            hasher.Add(DriftTarget.RawX);
            hasher.Add(DriftTarget.RawZ);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Motion);
            writer.Add(SubState);
            writer.Add(Timer);
            writer.Add(IdleCheck);
            writer.Add(AlignTimer);
            writer.Add((ushort)Tilt);
            writer.Add(SettlePoint);
            writer.Add(DriftTarget);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Motion = (VehicleMotion)reader.ReadByte();
            SubState = reader.ReadByte();
            Timer = reader.ReadUShort();
            IdleCheck = reader.ReadUShort();
            AlignTimer = reader.ReadUShort();
            Tilt = (short)reader.ReadUShort();
            SettlePoint = reader.ReadWorldCoord();
            DriftTarget = reader.ReadWorldCoord();
        }
    }
}
