using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>The units pool as movers.</summary>
    internal sealed class UnitMovers : IMoverPool
    {
        private readonly EntityRegistry _entities;
        private readonly IStopPolicy _stops;

        public UnitMovers(EntityRegistry entities, IStopPolicy stops)
        {
            _entities = entities;
            _stops = stops;
        }

        public EntityKind Kind => EntityKind.Unit;

        public int HighWater => _entities.Units.HighWater;

        public bool IsAliveSlot(int slot) => _entities.Units.IsAliveSlot(slot) && _entities.Units.AtSlot(slot).Inside.IsNone; // occupants do not move (D13)

        public EntityId IdAt(int slot) => _entities.Units.IdAt(slot);

        public ref MoverState Mover(int slot) => ref _entities.Units.AtSlot(slot).Movement;

        public ref EntityTransform Transform(int slot) => ref _entities.Units.AtSlot(slot).Transform;

        public MovementStats Stats(int slot) => _entities.Definitions.UnitMovement(_entities.Units.AtSlot(slot).Definition);

        public TribeId Owner(int slot) => _entities.Units.AtSlot(slot).Owner;

        public int TurnPhase(int slot) => _entities.Units.AtSlot(slot).TurnSeed;

        public void Move(int slot, WorldCoord position, int altitude, Angle heading, long tick) =>
            _entities.MoveUnit(_entities.Units.IdAt(slot), position, altitude, heading, tick);

        public void SetMoving(int slot, bool moving, long tick)
        {
            ref UnitData unit = ref _entities.Units.AtSlot(slot);
            unit.Destination = unit.Movement.RequestedGoal;
            if (unit.Life == Populous.Simulation.Units.UnitLife.Dying)
            {
                return; // a thrown body (the electrocuted) lands and settles still dying
            }

            if (!moving && _stops.KeepsWalking(in unit))
            {
                return; // its activity stands it up if it is not sent on
            }

            UnitPose pose = moving ? UnitPose.Walking : UnitPose.Standing;
            if (unit.Pose != pose)
            {
                UnitPoses.Set(ref unit, pose, tick);
            }
        }

        /// <inheritdoc />
        ref readonly MoverState IMoverPoolView.Mover(int slot) => ref Mover(slot);

        /// <inheritdoc />
        ref readonly EntityTransform IMoverPoolView.Transform(int slot) => ref Transform(slot);
    }
}
