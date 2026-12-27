using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Movement;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// A vehicle (plan F7, D21; F12.1.2): where it is, who owns it, its life and movement, and how many ride it (who sits
    /// where is <see cref="Vehicles.VehicleCrew"/>'s).
    /// </summary>
    public struct VehicleData
    {
        /// <summary>Where it is.</summary>
        public EntityTransform Transform;

        /// <summary>Its vehicle definition.</summary>
        public DefinitionIndex Definition;

        /// <summary>Its tribe.</summary>
        public TribeId Owner;

        /// <summary>
        /// Health (plan F12, D5): its life and its idle timer in one counter, the definition's life when made.
        /// </summary>
        public int Health;

        /// <summary>People aboard (seats taken). Written only by <see cref="Vehicles.VehicleCrew"/>.</summary>
        public byte Riders;

        /// <summary>Crew marks (<see cref="Vehicles.VehicleFlags"/>).</summary>
        public Vehicles.VehicleFlags Flags;

        /// <summary>Ticks left during which it stays put after someone boarded.</summary>
        public ushort BoardTicks;

        /// <summary>Movement (shared with units).</summary>
        public MoverState Movement;

        /// <summary>Vehicle motion state.</summary>
        public VehicleMotionState Motion;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Transform.WriteState(writer);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Health);
            writer.Add(Riders);
            writer.Add((byte)Flags);
            writer.Add(BoardTicks);
            Movement.WriteState(writer);
            Motion.WriteState(writer);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Transform.ReadState(reader);
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Health = reader.ReadInt();
            Riders = reader.ReadByte();
            Flags = (Populous.Simulation.Vehicles.VehicleFlags)reader.ReadByte();
            BoardTicks = reader.ReadUShort();
            Movement.ReadState(reader);
            Motion.ReadState(reader);
        }
    }
}
