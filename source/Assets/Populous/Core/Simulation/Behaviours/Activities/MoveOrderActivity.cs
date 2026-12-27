using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>move-order</c> (plan F8.3): walks to the order's point through <see cref="MovementOrders.Begin"/> (walking groups
    /// are made by the move handler for the units that start at issue; a queued move that becomes current later walks
    /// alone). Done once the mover is settled (in its waiting space, or stopped near for the shaman); Failed when the
    /// movement gave up (it then waits where it stands). A replacing order needs nothing undone: its Begin replaces the route.
    /// A walker whose tribe takes vehicles by itself (plan F12.1.4, <see cref="VehicleAutoUse"/>) may first walk to a vehicle and
    /// get on; the order then rides (<see cref="RidingActivity"/>) and, once let out, is walked to its end without a vehicle.
    /// </summary>
    public sealed class MoveOrderActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Walking.</summary>
        public const byte WalkStep = 0;

        /// <summary>The unit is not a mover: the order fails on its next turn.</summary>
        public const byte CannotMoveStep = 1;

        /// <summary>Walking to the vehicle it took (<see cref="UnitActivity.Other"/>) to get on.</summary>
        public const byte ToVehicleStep = 2;

        // Re-aims the walk to the vehicle when its boarding point moved this far.
        private const int RetargetUnits = MapMetrics.UnitsPerCell / 2;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.MoveOrder;

        /// <inheritdoc />
        /// <remarks>Not while it waits at the shore for its boat or balloon (<see cref="ToVehicleStep"/>).</remarks>
        public bool IsWalkingTo(in UnitData unit) => unit.Activity.Step != ToVehicleStep;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref OrderRecord order = ref world.Orders.Get(unit.Activity.Order);
            unit.Activity.Point = order.Point;
            if (unit.VehicleOrder != unit.Activity.Order)
            {
                unit.VehicleOrder = OrderHandle.None;
                if (VehicleAutoUse.TryPick(world, in unit, unit.Transform.Position, order.Point, out EntityId vehicle))
                {
                    unit.VehicleOrder = unit.Activity.Order;
                    unit.Activity.Other = vehicle;
                    ActivityMachine.NextStep(ref unit.Activity, ToVehicleStep);
                    if (WalkToVehicle(in context, ref unit))
                    {
                        return;
                    }
                }
            }

            Walk(in context, ref unit);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            if (unit.Activity.Step == ToVehicleStep)
            {
                if (unit.Movement.Status == MoveStatus.Failed)
                {
                    Walk(in context, ref unit); // no way to the vehicle: on foot
                    return ActivityResult.Continue;
                }

                return TowardVehicle(in context, ref unit);
            }

            if (unit.Movement.Status == MoveStatus.Failed && unit.Activity.Step == WalkStep && Units.NavFailed.AppliesTo(context.World, in unit)
                && MovementOrders.LoseAfterFailure(context.World, context.Id, context.Tick))
            {
                // Its walk gave up (stuck, no route): it stands lost, its order waiting, and wears down unless it gets out
                // (NavFailed retries the walk; navigation stalls C7).
                return ActivityResult.Continue;
            }

            if (unit.Activity.Step == CannotMoveStep || unit.Movement.Status == MoveStatus.Failed)
            {
                return ActivityResult.Failed;
            }

            return unit.Movement.IsMoving ? ActivityResult.Continue : ActivityResult.Done;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        // Walks the order on foot.
        private static void Walk(in ActivityContext context, ref UnitData unit)
        {
            ActivityMachine.NextStep(ref unit.Activity, WalkStep);
            if (!MovementOrders.Begin(context.World, context.Id, unit.Activity.Point, context.Tick))
            {
                ActivityMachine.NextStep(ref unit.Activity, CannotMoveStep);
            }
        }

        // Starts (or re-aims) the walk to the vehicle's boarding point; false when it cannot move.
        private static bool WalkToVehicle(in ActivityContext context, ref UnitData unit)
        {
            WorldCoord goal = BoardActivity.Goal(context.World, unit.Activity.Other);
            unit.Activity.Target = EntityId.None;
            unit.Activity.Timer = 0;
            return MovementOrders.Begin(context.World, context.Id, goal, context.Tick, exact: true);
        }

        // On the way to the vehicle: gets on within reach (the order goes on riding), else follows it; walks the order when the
        // vehicle can no longer be taken.
        private static ActivityResult TowardVehicle(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            EntityId vehicle = unit.Activity.Other;
            if (!world.Entities.Vehicles.IsAlive(vehicle) || world.Entities.Vehicles.IsDestroyRequested(vehicle) || !world.Crew.CanBoard(world, vehicle, in unit))
            {
                Walk(in context, ref unit);
                return ActivityResult.Continue;
            }

            ref readonly VehicleData data = ref world.Entities.Vehicles.ReadAtSlot(vehicle.Index);
            WorldCoord goal = BoardActivity.Goal(world, vehicle);
            if (BoardActivity.InReach(world, unit.Transform.Position, goal, in data))
            {
                OrderHandle order = unit.Activity.Order;
                if (world.Crew.Board(world, vehicle, context.Id, context.Tick, context.Events))
                {
                    ActivityMachine.Change(in context, ref unit, ActivityKinds.Riding, order, ActivityExit.Replaced);
                    return ActivityResult.Continue;
                }

                Walk(in context, ref unit);
                return ActivityResult.Continue;
            }

            if (!unit.Movement.IsMoving || !world.Map.Metrics.IsWithinUnits(goal, unit.Movement.RequestedGoal, RetargetUnits))
            {
                if (!WalkToVehicle(in context, ref unit))
                {
                    Walk(in context, ref unit);
                }
            }

            return ActivityResult.Continue;
        }
    }
}
