using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Units;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Order <c>GuardShaman</c> (ActivityKind 41; given by the key <c>G</c>): walk to the shaman, or to the door of the
    /// building she is in; every <see cref="CheckEveryTurns"/> turns, while farther than <see cref="NearUnits"/> on an axis,
    /// walk again when she has moved more than <see cref="RewalkUnits"/> on an axis from the walk's goal (or the walk ended).
    /// Near her the guards stand about her and look around, so a group gathers round her and goes with her wherever she walks.
    /// Ends when she is dead or gone, or aboard a vehicle.
    /// </summary>
    public sealed class GuardShamanActivity : IUnitActivityHandler
    {
        /// <summary>Near the shaman within this many world units on both axes (0x338).</summary>
        public const int NearUnits = 823;

        /// <summary>The walk is re-aimed when she is this far from its goal on an axis (more than 0x1b7).</summary>
        public const int RewalkUnits = 439;

        /// <summary>Turns between two checks (the person's command clock).</summary>
        public const int CheckEveryTurns = 4;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.GuardShaman;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Target = world.Orders.Get(a.Order).Target;
            if (TryGoal(world, a.Target, out WorldCoord goal))
            {
                a.Point = goal;
                MovementOrders.Begin(world, context.Id, goal, context.Tick);
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!TryGoal(world, a.Target, out WorldCoord goal))
            {
                return ActivityResult.Done;
            }

            if (!context.Every(CheckEveryTurns) || IdleMoves.WithinBox(world, unit.Transform.Position, goal, NearUnits))
            {
                return ActivityResult.Continue;
            }

            if (!unit.Movement.IsMoving || !IdleMoves.WithinBox(world, unit.Movement.RequestedGoal, goal, RewalkUnits))
            {
                a.Point = goal;
                MovementOrders.Begin(world, context.Id, goal, context.Tick);
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        /// <summary>
        /// Where a guard of <paramref name="shaman"/> heads: her position, or the door of the building she is in; false when she
        /// is dead, dying or aboard a vehicle (the order ends).
        /// </summary>
        public static bool TryGoal(World world, EntityId shaman, out WorldCoord goal)
        {
            goal = default;
            EntityPool<UnitData> units = world.Entities.Units;
            if (shaman.Kind != EntityKind.Unit || !units.IsAlive(shaman) || units.IsDestroyRequested(shaman))
            {
                return false;
            }

            ref UnitData her = ref units.Get(shaman);
            if (her.Life == UnitLife.Dying || her.InVehicle)
            {
                return false;
            }

            if (her.InBuilding && world.Entities.Buildings.IsAlive(her.Inside))
            {
                goal = BuildingPoints.Door(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(her.Inside));
                return true;
            }

            goal = her.Transform.Position;
            return true;
        }
    }
}
