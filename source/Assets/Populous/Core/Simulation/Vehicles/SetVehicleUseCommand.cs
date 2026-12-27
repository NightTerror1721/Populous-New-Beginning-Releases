using System;
using Populous.Data.Definitions;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// <c>tribe.vehicle-use</c> (plan F12.1.4): how the acting tribe's people take vehicles by themselves from now on. A = the
    /// <see cref="VehicleUse"/> value, or −1 for the rules' default for its control.
    /// </summary>
    public struct SetVehicleUseCommand : ICommand
    {
        /// <summary>The mode, or null for the default.</summary>
        public VehicleUse? Use;

        /// <summary>A command.</summary>
        public SetVehicleUseCommand(VehicleUse? use)
        {
            Use = use;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = Use.HasValue ? (long)Use.Value : -1;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Use = payload.A < 0 ? (VehicleUse?)null : (VehicleUse)Math.Min(payload.A, byte.MaxValue);
    }
}
