using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Vehicles
{
    /// <summary>Who rides which vehicle, seat by seat, read only (what presentation, UI and the console see of <see cref="VehicleCrew"/>).</summary>
    public interface IVehicleCrewView
    {
        /// <inheritdoc cref="VehicleCrew.MaxSeats"/>
        int MaxSeats { get; }

        /// <inheritdoc cref="VehicleCrew.At"/>
        EntityId At(int vehicleSlot, int seat);

        /// <inheritdoc cref="VehicleCrew.Driver"/>
        EntityId Driver(int vehicleSlot);

        /// <inheritdoc cref="VehicleCrew.RidersOf"/>
        int RidersOf(EntityId vehicle, Span<EntityId> into);

        /// <inheritdoc cref="VehicleCrew.IsUsable(int)"/>
        bool IsUsable(int vehicleSlot);

        /// <inheritdoc cref="VehicleCrew.TryFindRestSpot"/>
        bool TryFindRestSpot(int vehicleSlot, WorldCoord near, out WorldCoord spot);
    }
}
