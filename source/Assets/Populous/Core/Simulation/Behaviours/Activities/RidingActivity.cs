using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Orders;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Riding a vehicle (ActivityKind 39; the original state 30 <c>WAIT_IN_VEHICLE</c>). Without an order it is the rider's
    /// idle activity: it sits until it is off the vehicle. With an order (every order but a board order is ridden) it follows
    /// the original's choice at the start of the order: a rider of a boat that can be used at a shore, whose goal can be walked
    /// to from the disembark point, jumps out there and walks (the order starts again on foot when it lands); otherwise the
    /// vehicle is sent to the order's point and the rider stays aboard. When the vehicle comes within <c>orderDoneWithin</c> of
    /// the point a move order is done (a forced one, the last of its list, makes the rider leave: Shift), any other order is
    /// carried on foot from the disembark point; a vehicle that stops short lets its riders out to walk on (the landing of Q6).
    /// A shooter aboard fires from its seat (<see cref="Combat.RiderGuard"/>, F12.2). Only the steerer (the first seat riding
    /// with an order) sends the vehicle; the others ride along, and the next one takes it on to his own point when it stops.
    /// The vehicle sets off only once its boarding wait is over. A rider who took the vehicle by himself (plan F12.1.4) always
    /// rides and is let out near the goal (a balloon within <c>balloonUnloadWithin</c>) or where the vehicle stops. Failed when
    /// there is no way off.
    /// </summary>
    public sealed class RidingActivity : IUnitActivityHandler
    {
        /// <summary>Riding toward the order's point (or idle, without an order).</summary>
        public const byte RideStep = 0;

        /// <summary>Getting off now to walk the order on foot.</summary>
        public const byte LeaveStep = 1;

        /// <summary>Waiting for the vehicle's boarding wait to end before it sets off.</summary>
        public const byte WaitStep = 2;

        /// <summary>The order cannot be carried out.</summary>
        public const byte FailedStep = 255;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Riding;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Step = RideStep;
            a.Timer = 0;
            if (!unit.InVehicle)
            {
                a.Step = FailedStep;
                return;
            }

            a.Other = unit.Inside;
            if (a.Order.IsNone)
            {
                return;
            }

            World world = context.World;
            OrderRecord record = world.Orders.Get(a.Order);
            a.Point = record.Point;
            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.ReadAtSlot(unit.Inside.Index);
            if (!TookItHimself(in unit) && WalksFromHere(world, in vehicle, record.Point))
            {
                a.Step = LeaveStep;
                return;
            }

            if (vehicle.BoardTicks > 0)
            {
                a.Step = WaitStep;
                return;
            }

            if (Steerer(world, unit.Inside) == context.Id && !MovementOrders.Begin(world, unit.Inside, record.Point, context.Tick))
            {
                a.Step = FailedStep;
            }
        }

        /// <summary>
        /// The rider who steers <paramref name="vehicle"/>: the first seat (the driver first) riding with an order, or none. Only he
        /// sends the vehicle; the others ride along and get off at their point or where it stops.
        /// </summary>
        public static EntityId Steerer(World world, EntityId vehicle)
        {
            VehicleCrew crew = world.Crew;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int seat = 0; seat < crew.MaxSeats; seat++)
            {
                EntityId id = crew.At(vehicle.Index, seat);
                if (id.IsNone || !units.IsAlive(id))
                {
                    continue;
                }

                ref readonly UnitActivity a = ref units.ReadAtSlot(id.Index).Activity;
                if (a.Kind == ActivityKinds.Riding && !a.Order.IsNone && (a.Step == RideStep || a.Step == WaitStep))
                {
                    return id;
                }
            }

            return EntityId.None;
        }

        /// <summary>True when <paramref name="unit"/> rides for the order it took the vehicle for by itself (plan F12.1.4).</summary>
        public static bool TookItHimself(in UnitData unit) => !unit.VehicleOrder.IsNone && unit.VehicleOrder == unit.Activity.Order;

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            World world = context.World;
            if (!unit.InVehicle || !world.Entities.Vehicles.IsAlive(unit.Inside))
            {
                return a.Order.IsNone ? ActivityResult.Done : ActivityResult.Failed; // put off (its vehicle died, a removal)
            }

            if (a.Step == FailedStep)
            {
                return ActivityResult.Failed;
            }

            if (VehicleLifeSystem.IsWrecked(in world.Entities.Vehicles.ReadAtSlot(unit.Inside.Index)))
            {
                return ActivityResult.Continue; // going down with it: thrown out when it is removed (vehicles.life)
            }

            Combat.RiderGuard.Turn(in context, ref unit); // a shooter fires from its seat (F12.2)
            if (a.Order.IsNone)
            {
                return ActivityResult.Continue;
            }

            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.ReadAtSlot(unit.Inside.Index);

            if (a.Step == LeaveStep)
            {
                return GetOff(in context, in vehicle);
            }

            if (a.Step == WaitStep)
            {
                if (vehicle.BoardTicks > 0)
                {
                    return ActivityResult.Continue;
                }

                a.Step = RideStep;
                if (Steerer(world, unit.Inside) != context.Id)
                {
                    return ActivityResult.Continue;
                }

                return MovementOrders.Begin(world, unit.Inside, a.Point, context.Tick) ? ActivityResult.Continue : ActivityResult.Failed;
            }

            EntityId steerer = Steerer(world, unit.Inside);
            if (!vehicle.Movement.IsMoving && vehicle.Movement.RequestedGoal != a.Point)
            {
                if (steerer == context.Id)
                {
                    // Takes over a vehicle that stopped for someone else (he got off): send it to his own point.
                    return MovementOrders.Begin(world, unit.Inside, a.Point, context.Tick) ? ActivityResult.Continue : ActivityResult.Failed;
                }

                if (!steerer.IsNone && vehicle.Movement.RequestedGoal != world.Entities.Units.ReadAtSlot(steerer.Index).Activity.Point)
                {
                    return ActivityResult.Continue; // the steerer has not sent it yet
                }
            }

            OrderRecord record = world.Orders.Get(a.Order);
            VehicleRules rules = world.Definitions.Source.VehicleRules;
            bool there = world.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, a.Point, rules.OrderDoneWithin);
            if (!there && Lands(world, in vehicle, a.Point))
            {
                // A boat come within landingWithin of the shore cell it makes for (in the original: VF_IN_LANDING_STAGE) lets
                // out whoever goes on by land: they jump ashore and walk on. The boat stops there if he steered it.
                EntityId carrier = unit.Inside;
                bool steered = Steerer(world, carrier) == context.Id;
                ActivityResult left = GetOff(in context, in vehicle);
                if (steered && Steerer(world, carrier).IsNone)
                {
                    MovementOrders.Stop(world, carrier, context.Tick);
                }

                return left;
            }

            if (TookItHimself(in unit))
            {
                // A vehicle taken by himself lets him out near the goal (a balloon within balloonUnloadWithin) or where it
                // stops; he walks the rest.
                bool near = world.Definitions.Vehicle(vehicle.Definition).Flies
                    && world.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, a.Point, rules.BalloonUnloadWithin);
                return near || there || !vehicle.Movement.IsMoving ? GetOff(in context, in vehicle) : ActivityResult.Continue;
            }

            if (there && record.Kind == OrderKind.Move)
            {
                // A forced (Shift) order that is the last of the list makes the rider leave when it is done; a normal one keeps
                // him aboard.
                if ((record.Flags & OrderFlags.Force) != 0 && world.OrderQueues.Count(context.Slot) <= 1)
                {
                    return GetOff(in context, in vehicle);
                }

                return ActivityResult.Done;
            }

            if (there || !vehicle.Movement.IsMoving)
            {
                return GetOff(in context, in vehicle); // at the point, or stopped short of it (a shore): walk on from there
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Shooting && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        /// <summary>
        /// True when a rider of <paramref name="vehicle"/> given an order to <paramref name="goal"/> gets off now and walks: a
        /// vessel usable at a shore whose disembark point and the goal are on the same land.
        /// </summary>
        public static bool WalksFromHere(World world, in VehicleData vehicle, WorldCoord goal)
        {
            if (world.Definitions.Vehicle(vehicle.Definition).Flies || !VehicleCrew.IsUsable(world, in vehicle)
                || !DisembarkPoint.Find(world, in vehicle, out WorldCoord point))
            {
                return false;
            }

            NavLayer land = DisembarkPoint.LandLayer(world);
            NavMetrics nav = world.Navigation.Metrics;
            return land != null && land.Regions.AreConnected(nav.NodeOf(point), nav.NodeOf(goal));
        }

        /// <summary>
        /// True when a vessel making for a shore point is within <c>landingWithin</c> of it (on both axes) and has a disembark point
        /// on the same land as <paramref name="goal"/>: its riders for that goal get off there.
        /// </summary>
        public static bool Lands(World world, in VehicleData vehicle, WorldCoord goal)
        {
            if (world.Definitions.Vehicle(vehicle.Definition).Flies || !vehicle.Movement.IsMoving
                || !world.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, vehicle.Movement.Goal, world.Definitions.Source.VehicleRules.LandingWithin)
                || !DisembarkPoint.Find(world, in vehicle, out WorldCoord point)
                || !world.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, point, MapMetrics.UnitsPerCell))
            {
                return false;
            }

            NavLayer land = DisembarkPoint.LandLayer(world);
            NavMetrics nav = world.Navigation.Metrics;
            return land != null && land.Regions.AreConnected(nav.NodeOf(point), nav.NodeOf(goal));
        }

        // Jumps off toward the disembark point; the order carries on on foot once it lands. Failed when there is none.
        private static ActivityResult GetOff(in ActivityContext context, in VehicleData vehicle)
        {
            World world = context.World;
            if (!DisembarkPoint.Find(world, in vehicle, out WorldCoord point))
            {
                return ActivityResult.Failed;
            }

            world.Crew.Leave(world, context.Id, point, false, context.Tick, context.Events);
            return ActivityResult.Continue; // the leave ended this activity: the order starts again when the unit lands
        }
    }
}
