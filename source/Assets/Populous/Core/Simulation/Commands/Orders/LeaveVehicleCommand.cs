using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "vehicle.leave" (sent by the vehicle popup's button with "everyone"): the acting tribe's riders of <see cref="Vehicle"/>
    /// drop their orders and get off as soon as its disembark point is valid. A = vehicle id (raw), B = 1 for everyone, 0 for
    /// the driver only (scripts).
    /// </summary>
    public struct LeaveVehicleCommand : ICommand
    {
        /// <summary>The vehicle.</summary>
        public EntityId Vehicle;

        /// <summary>True: everyone aboard; false: the driver only.</summary>
        public bool Everyone;

        /// <summary>A command.</summary>
        public LeaveVehicleCommand(EntityId vehicle, bool everyone)
        {
            Vehicle = vehicle;
            Everyone = everyone;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Vehicle.Raw);
            payload.B = Everyone ? 1 : 0;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Vehicle = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            Everyone = payload.B != 0;
        }
    }
}
