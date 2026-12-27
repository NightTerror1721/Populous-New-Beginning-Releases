using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>The vehicles pool as movers.</summary>
    internal sealed class VehicleMovers : IMoverPool
    {
        private readonly EntityRegistry _entities;

        public VehicleMovers(EntityRegistry entities)
        {
            _entities = entities;
        }

        public EntityKind Kind => EntityKind.Vehicle;

        public int HighWater => _entities.Vehicles.HighWater;

        public bool IsAliveSlot(int slot) => _entities.Vehicles.IsAliveSlot(slot);

        public EntityId IdAt(int slot) => _entities.Vehicles.IdAt(slot);

        public ref MoverState Mover(int slot) => ref _entities.Vehicles.AtSlot(slot).Movement;

        public ref EntityTransform Transform(int slot) => ref _entities.Vehicles.AtSlot(slot).Transform;

        public MovementStats Stats(int slot) => _entities.Definitions.Vehicle(_entities.Vehicles.AtSlot(slot).Definition).Movement;

        public TribeId Owner(int slot) => _entities.Vehicles.AtSlot(slot).Owner;

        public int TurnPhase(int slot) => slot;

        public void Move(int slot, WorldCoord position, int altitude, Angle heading, long tick) =>
            _entities.MoveVehicle(_entities.Vehicles.IdAt(slot), position, altitude, heading, tick);

        public void SetMoving(int slot, bool moving, long tick)
        {
            ref VehicleData vehicle = ref _entities.Vehicles.AtSlot(slot);
            if (vehicle.Motion.Motion == VehicleMotion.Stand || vehicle.Motion.Motion == VehicleMotion.Travel || vehicle.Motion.Motion == VehicleMotion.DriftToShore)
            {
                vehicle.Motion.Motion = moving ? VehicleMotion.Travel : VehicleMotion.Stand;
                if (moving)
                {
                    vehicle.Motion.SubState = 0;
                }
            }
        }

        /// <inheritdoc />
        ref readonly MoverState IMoverPoolView.Mover(int slot) => ref Mover(slot);

        /// <inheritdoc />
        ref readonly EntityTransform IMoverPoolView.Transform(int slot) => ref Transform(slot);
    }
}
