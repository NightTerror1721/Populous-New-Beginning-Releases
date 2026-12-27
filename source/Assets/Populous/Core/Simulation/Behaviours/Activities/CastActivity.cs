using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spells;
using Populous.Simulation.Terrain;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// The shaman's cast (plan F10.10), one of the original's two: in range when it is ordered (packet 0x51) she casts at once
    /// (<see cref="StartOrderedInRange"/>), at the exact point and with the thing pointed at, which a spell that follows its
    /// target keeps after through the trance and the flight; out of range (packet 0x6e) she walks until the point is in range
    /// (checked every 4th turn) and casts at the centre of its cell, the thing forgotten. Then she pays and stands in the cast
    /// pose facing it (state 22, 8 turns), launches her shot 6 turns in (spell state 3), and the order ends when the pose does.
    /// Aboard a vehicle she casts from her seat and the vehicle is sent toward the point until it is in range (F12.2). Inside a
    /// building (a drum tower) she casts from there when the point is in range from it (<see cref="CastsFromInside"/>), else
    /// she comes out and walks. The order's <c>Distribution</c> holds the spell, encoded below −1 (see
    /// <see cref="Casting.OrderValueOf"/>).
    /// </summary>
    public sealed class CastActivity : IUnitActivityHandler
    {
        /// <summary>Walking into range.</summary>
        public const byte WalkStep = 0;

        /// <summary>The trance.</summary>
        public const byte TranceStep = 1;

        /// <summary>The rest of the cast pose after the shot.</summary>
        public const byte AfterStep = 2;

        // The walk's timer while the cast is one ordered in range (it never walked): no wait, exact point, its target kept.
        private const ushort OrderedInRange = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Cast;

        /// <summary>True while <paramref name="unit"/> stands in her spell trance (the original state 0x16).</summary>
        public static bool IsInTrance(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Cast && (unit.Activity.Step == TranceStep || unit.Activity.Step == AfterStep);

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            OrderRecord order = context.World.Orders.Get(a.Order);
            int spell = Casting.SpellOfOrder(order.Distribution);
            bool inRange = (order.Flags & OrderFlags.ApproachOnly) == 0 && SpellRange.InRange(context.World, context.Id, spell, order.Point);
            a.Point = order.Point;
            a.Target = inRange ? order.Target : EntityId.None;
            a.SubTimer = (ushort)spell;
            a.Step = WalkStep;
            a.Timer = inRange ? OrderedInRange : (ushort)0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            int spell = a.SubTimer;
            SpellRules rules = world.Definitions.Source.SpellRules;
            switch (a.Step)
            {
                case WalkStep:
                    if (world.SpellCharging.CanPay(unit.Owner, spell) != CastRefusal.None)
                    {
                        return ActivityResult.Failed;
                    }

                    if (unit.InBuilding && (!CastsFromBuilding(world, in unit) || !CastsFrom(world, context.Id, spell, a.Point)))
                    {
                        // Out of range from inside, a spell refused there, or a building she cannot cast from (hidden in a hut,
                        // or no longer finished): she comes out and walks (OrderIssue's rule).
                        HutOccupancy.Leave(world, context.Id, context.Tick, context.Events);
                        return ActivityResult.Continue;
                    }

                    if (!SpellRange.InRange(world, context.Id, spell, a.Point))
                    {
                        a.Timer = 0; // she walks: from here on it is the other cast
                        a.Target = EntityId.None;
                        if (unit.InVehicle)
                        {
                            return Ride(in context, in unit) ? ActivityResult.Continue : ActivityResult.Failed;
                        }

                        if (!unit.Movement.IsMoving && !MovementOrders.Begin(world, context.Id, a.Point, context.Tick))
                        {
                            return ActivityResult.Failed;
                        }

                        return ActivityResult.Continue;
                    }

                    if (a.Timer != OrderedInRange && !context.Every(rules.RangeCheckTurns))
                    {
                        return ActivityResult.Continue;
                    }

                    if (Casting.RefusesTarget(world, spell, context.Id, a.Point) != CastRefusal.None)
                    {
                        return ActivityResult.Continue;
                    }

                    if ((world.Orders.Get(a.Order).Flags & OrderFlags.ApproachOnly) != 0)
                    {
                        Stop(in context, in unit);
                        IdleMoves.FaceTowards(in context, in unit, a.Point, 2);
                        return ActivityResult.Done;
                    }

                    // The shot leaves on the spell's TranceTurns-th update. The spell of a cast ordered in range is made before
                    // the turn's update and counts this turn already; the one of a walk is made in it, and starts the next.
                    return StartTrance(in context, ref unit, rules.TranceTurns - 1 - IntMath.Bit(a.Timer == OrderedInRange))
                        ? ActivityResult.Continue
                        : ActivityResult.Failed;
                case TranceStep:
                    a.Point = Casting.FollowedPoint(world, spell, a.Target, a.Point);
                    if (a.Timer > 0)
                    {
                        a.Timer--;
                        return ActivityResult.Continue;
                    }

                    if (!PendingCasts.Launch(world, context.Id, unit.Owner, spell, a.Point, a.Target))
                    {
                        return ActivityResult.Failed;
                    }

                    a.Step = AfterStep;
                    a.Target = EntityId.None;
                    a.Timer = (ushort)Math.Max(0, rules.CastPoseTurns - rules.TranceTurns - 1); // the pose lasts CastPoseTurns, counted as the trance is
                    return ActivityResult.Continue;
                default:
                    if (a.Timer > 0)
                    {
                        a.Timer--;
                        return ActivityResult.Continue;
                    }

                    UnitPoses.Set(ref unit, RestPose(world, in unit), context.Tick);
                    return ActivityResult.Done; // the timer ran out, back to her default state
            }
        }

        /// <summary>
        /// Starts the trance of a cast ordered in range as soon as it is ordered: the original's click creates the spell at
        /// once, whatever she is doing, so a fight that takes her back before her next turn does not keep the shot from leaving
        /// (<see cref="PendingCasts"/>). Any other cast waits for her turn. The shot leaves on the same turn as one started on
        /// her turn.
        /// </summary>
        internal static void StartOrderedInRange(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            if (a.Kind != ActivityKinds.Cast || a.Step != WalkStep || a.Timer != OrderedInRange
                || Casting.RefusesTarget(context.World, a.SubTimer, context.Id, a.Point) != CastRefusal.None)
            {
                return;
            }

            StartTrance(in context, ref unit, context.World.Definitions.Source.SpellRules.TranceTurns - 1);
        }

        // She pays, stops, faces the point and stands in the cast pose; the shot leaves after turnsLeft of her turns. False when
        // the tribe cannot pay.
        private static bool StartTrance(in ActivityContext context, ref UnitData unit, int turnsLeft)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            int spell = a.SubTimer;
            if (!Casting.Pay(world, unit.Owner, spell))
            {
                return false;
            }

            Stop(in context, in unit);
            Aim(world, ref a);
            IdleMoves.FaceTowards(in context, in unit, a.Point, 2);
            UnitPoses.Set(ref unit, UnitPose.Casting, context.Tick);
            world.Events?.Emit(Casting.VoiceEvent(context.Tick, unit.Owner, spell, context.Id));
            a.Step = TranceStep;
            a.Timer = (ushort)Math.Max(0, turnsLeft);
            return true;
        }

        // Where the shot will go, fixed as the trance starts: ordered in range, the exact point, a building's own place (the
        // point of a building is its door, which only the range and the walk go by); after a walk, the centre of the point's
        // cell and no target (zeros for the thing).
        private static void Aim(World world, ref UnitActivity a)
        {
            if (a.Timer != OrderedInRange)
            {
                MapMetrics metrics = world.Map.Metrics;
                a.Point = metrics.CellCenter(metrics.CellOf(a.Point));
                a.Target = EntityId.None;
                return;
            }

            if (a.Target.Kind == EntityKind.Building)
            {
                a.Point = world.EffectServices.PositionOf(a.Target, a.Point);
            }
        }

        /// <summary>
        /// True when <paramref name="unit"/>, inside a drum tower, makes its current order there: a cast (not a walk into
        /// range) whose point is in range from inside, the drum tower's bonus and her height on it included (the range the ring
        /// shows). She casts from her tower and stays in it. <see cref="InsideActivity"/> keeps her in for it; out of range she
        /// comes out and walks.
        /// </summary>
        public static bool CastsFromInside(World world, EntityId id, in UnitData unit)
        {
            if (!unit.InBuilding)
            {
                return false;
            }

            OrderHandle current = world.OrderQueues.Current(id.Index);
            if (current.IsNone)
            {
                return false;
            }

            OrderRecord order = world.Orders.Get(current);
            return order.Kind == OrderKind.Cast && (order.Flags & OrderFlags.ApproachOnly) == 0 && CastsFromBuilding(world, in unit)
                && CastsFrom(world, id, Casting.SpellOfOrder(order.Distribution), order.Point);
        }

        // Only a building that shows its occupant (the drum tower, HutOccupancy.IsShown), finished and standing: from a hut she
        // comes out as before.
        private static bool CastsFromBuilding(World world, in UnitData unit)
        {
            EntityId building = unit.Inside;
            return HutOccupancy.IsShown(world, building) && !world.Entities.Buildings.IsDestroyRequested(building)
                && world.Entities.Buildings.Get(building).Phase == BuildingPhase.Active;
        }

        // She can cast at the point from where she is: in range and not refused there.
        private static bool CastsFrom(World world, EntityId id, int spell, WorldCoord point) =>
            SpellRange.InRange(world, id, spell, point) && Casting.RefusesTarget(world, spell, id, point) == CastRefusal.None;

        // Her pose once the cast is over: a drum tower's guard sits again, anyone else stands.
        private static UnitPose RestPose(World world, in UnitData unit) =>
            unit.InBuilding && HutOccupancy.IsShown(world, unit.Inside) ? UnitPose.Sitting : UnitPose.Standing;

        // Out of range aboard (the original: her walk is her vehicle's): the vehicle is sent toward the point unless it already
        // goes there or another rider steers it.
        private static bool Ride(in ActivityContext context, in UnitData unit)
        {
            World world = context.World;
            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.ReadAtSlot(unit.Inside.Index);
            if (VehicleLifeSystem.IsWrecked(in vehicle))
            {
                return true; // going down with it
            }

            WorldCoord goal = world.Map.Metrics.Wrap(unit.Activity.Point);
            if ((vehicle.Movement.IsMoving && vehicle.Movement.RequestedGoal == goal) || !RidingActivity.Steerer(world, unit.Inside).IsNone)
            {
                return true; // on its way, or a rider with an order steers it (only one sends the vehicle, PR B): she rides along
            }

            return MovementOrders.Begin(world, unit.Inside, goal, context.Tick);
        }

        // She stops where she is: on foot her own walk, aboard the vehicle she sent toward her point.
        private static void Stop(in ActivityContext context, in UnitData unit)
        {
            World world = context.World;
            if (unit.InBuilding)
            {
                return; // casting from inside: no walk to stop
            }

            if (!unit.InVehicle)
            {
                MovementOrders.Stop(world, context.Id, context.Tick);
                return;
            }

            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.ReadAtSlot(unit.Inside.Index);
            if (vehicle.Movement.IsMoving && vehicle.Movement.RequestedGoal == world.Map.Metrics.Wrap(unit.Activity.Point))
            {
                MovementOrders.Stop(world, unit.Inside, context.Tick);
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Activity.Step == TranceStep && reason == ActivityExit.Replaced)
            {
                // Paid: the shot still leaves when the trance would have ended, even if a fight or a new order took her out of
                // it (the original lets both happen).
                ref UnitActivity a = ref unit.Activity;
                context.World.PendingCasts.Add(context.Id, unit.Owner, a.SubTimer, a.Point, a.Target, a.Timer);
            }

            if (IsInTrance(in unit) && reason == ActivityExit.Replaced)
            {
                // Paid, so done: the original's cast is a state with no order to go back to. Left in the queue, the fight over,
                // she cast it again and paid again (the same spell twice in a row on the same place).
                context.World.OrderQueues.Remove(context.Id.Index, unit.Activity.Order);
            }

            if (IsInTrance(in unit) && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, RestPose(context.World, in unit), context.Tick);
            }
        }
    }
}
