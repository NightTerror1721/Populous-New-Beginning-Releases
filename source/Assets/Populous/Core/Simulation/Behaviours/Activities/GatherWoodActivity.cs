using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>gather-wood</c>: to the order's area (within <c>nearPointUnits</c>), find a free source around the order point
    /// (<see cref="WoodSources"/>; the clicked kind first, then both), reserve it, walk to it, chop (<c>chopTurns</c>, pile
    /// <c>pileChopTurns</c>), take a load. With a later order queued the order is done; else the order's distributor names a
    /// consumer, the carrier walks to its entrance and drop point and delivers. No consumer: the order is done with the wood
    /// carried, and the unit's <c>wait</c> drops it as piles where it settles, next to the tree.
    /// </summary>
    public sealed class GatherWoodActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Walking to the order's area.</summary>
        public const byte ToAreaStep = 0;

        /// <summary>Looking for a source.</summary>
        public const byte FindStep = 1;

        /// <summary>Walking to the reserved source <see cref="UnitActivity.Target"/>.</summary>
        public const byte ToSourceStep = 2;

        /// <summary>Chopping; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte ChopStep = 3;

        /// <summary>Walking to the consumer <see cref="UnitActivity.Other"/>'s entrance.</summary>
        public const byte DeliverStep = 4;

        /// <summary>Walking to the consumer's drop point.</summary>
        public const byte DropStep = 5;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.GatherWood;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref OrderRecord order = ref context.World.Orders.Get(unit.Activity.Order);
            unit.Activity.Point = order.Point;
            if (!MovementOrders.Begin(context.World, context.Id, order.Point, context.Tick, exact: true))
            {
                unit.Activity.Step = 255;
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WoodRules rules = world.Definitions.Source.Behaviour.Wood;
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == 255 || unit.Movement.Status == MoveStatus.Failed)
            {
                return ActivityResult.Failed;
            }

            switch (a.Step)
            {
                case ToAreaStep:
                    // Near the point, or as near as the walk got (a point it cannot reach): look for wood from there.
                    if (IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, rules.NearPointUnits) || !unit.Movement.IsMoving)
                    {
                        a.Step = FindStep;
                    }

                    return ActivityResult.Continue;

                case FindStep:
                    return Find(in context, ref unit, rules);

                case ToSourceStep:
                    if (!Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
                    {
                        Wood.Unreserve(world, a.Target);
                        a.Target = EntityId.None;
                        a.Step = FindStep;
                        return ActivityResult.Continue;
                    }

                    if (WoodWork.Reached(in context, in unit, a.Target, rules))
                    {
                        a.Timer = WoodWork.StartChop(in context, ref unit, a.Target, rules);
                        a.Step = ChopStep;
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        WoodWork.WalkTo(in context, a.Target);
                    }

                    return ActivityResult.Continue;

                case ChopStep:
                    return Chop(in context, ref unit, rules);

                case DeliverStep:
                    return Deliver(in context, ref unit, rules);

                case DropStep:
                    return Drop(in context, ref unit, rules);

                default:
                    return ActivityResult.Failed;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == ToSourceStep || a.Step == ChopStep)
            {
                Wood.Unreserve(context.World, a.Target);
            }

            if ((a.Step == DeliverStep || a.Step == DropStep) && !a.Other.IsNone)
            {
                LeaveConsumer(in context, ref unit);
            }

            if (reason != ActivityExit.Destroyed)
            {
                WoodWork.StopWorking(in context, ref unit);
            }
        }

        private static ActivityResult Find(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            ref UnitActivity a = ref unit.Activity;
            if (unit.CarriedWood >= context.World.Definitions.Unit(unit.Definition).WoodCarry)
            {
                // Already full (ordered while carrying): straight to the delivery.
                return StartDelivery(in context, ref unit, rules);
            }

            if (!context.Budget.TryTake())
            {
                return ActivityResult.Continue; // refused: tries again next turn (D20)
            }

            World world = context.World;
            ref OrderRecord order = ref world.Orders.Get(a.Order);
            WoodSourceKinds kinds = KindsOf(world, order.Target);
            int keep = Wood.KeepOf(world, unit.Owner, (order.Flags & OrderFlags.KeepLastWood) != 0);
            if (!WoodSources.Find(world, a.Point, unit.Transform.Position, unit.Movement.BodyHeading, rules.SourceCells, kinds, keep, out EntityId source)
                && (kinds == WoodSourceKinds.Both
                    || !WoodSources.Find(world, a.Point, unit.Transform.Position, unit.Movement.BodyHeading, rules.SourceCells, WoodSourceKinds.Both, keep,
                        out source)))
            {
                return ActivityResult.Done; // nothing around the point: the order is over
            }

            Wood.Reserve(world, source);
            a.Target = source;
            a.Step = ToSourceStep;
            WoodWork.WalkTo(in context, source);
            return ActivityResult.Continue;
        }

        private static ActivityResult Chop(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
            {
                Wood.Unreserve(world, a.Target);
                WoodWork.StopWorking(in context, ref unit);
                a.Target = EntityId.None;
                a.Step = FindStep;
                return ActivityResult.Continue;
            }

            if (!WoodWork.ChopTurn(in context, a.Target, ref a.Timer))
            {
                return ActivityResult.Continue;
            }

            Wood.Unreserve(world, a.Target);
            int keep = Wood.KeepOf(world, unit.Owner, world.Orders.IsLive(a.Order) && (world.Orders.Get(a.Order).Flags & OrderFlags.KeepLastWood) != 0);
            int taken = WoodWork.EndChop(in context, ref unit, a.Target, keep);
            a.Target = EntityId.None;
            if (taken <= 0)
            {
                a.Step = FindStep;
                return ActivityResult.Continue;
            }

            // A later order waiting: this one is done (the original's "a later valid command is queued").
            if (world.OrderQueues.Count(context.Slot) > 1)
            {
                return ActivityResult.Done;
            }

            return StartDelivery(in context, ref unit, rules);
        }

        private static ActivityResult StartDelivery(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            ref OrderRecord order = ref world.Orders.Get(a.Order);
            if (order.Distribution < 0)
            {
                order.Distribution = world.WoodDistributions.Create(order.Tribe, order.Point);
            }

            EntityId consumer = world.WoodDistributions.Take(order.Distribution, world.WoodConsumers, rules, world.Map.Metrics, context.TurnIndex);
            if (consumer.IsNone || !world.WoodConsumers.TryGetInfo(consumer, out WoodConsumerInfo info))
            {
                return ActivityResult.Done; // nobody needs it: the wood is piled where the unit stands
            }

            world.WoodConsumers.AddIncoming(consumer, unit.CarriedWood);
            a.Other = consumer;
            a.Step = DeliverStep;
            MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
            return ActivityResult.Continue;
        }

        private static ActivityResult Deliver(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            // Every refresh period: a consumer that no longer needs this load (others fill it) is left.
            if (!world.WoodConsumers.TryGetInfo(a.Other, out WoodConsumerInfo info)
                || (context.Every(rules.RefreshEveryTurns) && info.Need + unit.CarriedWood <= 0))
            {
                return Retarget(in context, ref unit, rules);
            }

            if (WoodWork.Reached(in context, in unit, info.Entrance, rules))
            {
                if (info.PilesAtDoor)
                {
                    return DropAtDoor(in context, ref unit, rules, in info);
                }

                a.Step = DropStep;
                MovementOrders.Begin(world, context.Id, info.DropPoint, context.Tick, exact: true);
            }

            return ActivityResult.Continue;
        }

        private static ActivityResult Drop(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!world.WoodConsumers.TryGetInfo(a.Other, out WoodConsumerInfo info))
            {
                return Retarget(in context, ref unit, rules);
            }

            if (!WoodWork.Reached(in context, in unit, info.DropPoint, rules))
            {
                if (!unit.Movement.IsMoving)
                {
                    MovementOrders.Begin(world, context.Id, info.DropPoint, context.Tick, exact: true);
                }

                return ActivityResult.Continue;
            }

            int carried = unit.CarriedWood;
            int delivered = world.WoodConsumers.Deliver(a.Other, unit.Owner, carried);
            unit.CarriedWood -= delivered;
            world.WoodConsumers.AddIncoming(a.Other, -carried);
            LeaveDistribution(in context, ref unit);
            if (delivered > 0)
            {
                context.Events.Emit(WoodEvents.Delivered(context.Tick, context.Id, a.Other, delivered));
            }

            a.Other = EntityId.None;
            if (rules.KeepGathering && unit.CarriedWood == 0)
            {
                // D33 (off by default): back to the order's area for another load.
                a.Step = ToAreaStep;
                MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                return ActivityResult.Continue;
            }

            return ActivityResult.Done;
        }

        // A building site: the load is dropped at its door as piles (one per unit), where its need counts them and its own
        // fetchers carry them in; then back to the drop point.
        private static ActivityResult DropAtDoor(in ActivityContext context, ref UnitData unit, WoodRules rules, in WoodConsumerInfo info)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            int carried = unit.CarriedWood;
            Wood.Drop(world, context.Id, ref unit, info.Entrance, context.Tick, context.Events);
            world.WoodConsumers.AddIncoming(a.Other, -carried);
            LeaveDistribution(in context, ref unit);
            a.Other = EntityId.None;
            if (rules.KeepGathering && unit.CarriedWood == 0)
            {
                a.Step = ToAreaStep;
                MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                return ActivityResult.Continue;
            }

            MovementOrders.Begin(world, context.Id, info.DropPoint, context.Tick, exact: true);
            return ActivityResult.Done;
        }

        // The consumer is gone or needs no more: leave it and ask the distributor again.
        private static ActivityResult Retarget(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            ref OrderRecord order = ref context.World.Orders.Get(unit.Activity.Order);
            LeaveConsumer(in context, ref unit);
            context.World.WoodDistributions.MarkStale(order.Distribution);
            unit.Activity.Other = EntityId.None;
            return StartDelivery(in context, ref unit, rules);
        }

        private static void LeaveConsumer(in ActivityContext context, ref UnitData unit)
        {
            context.World.WoodConsumers.AddIncoming(unit.Activity.Other, -unit.CarriedWood);
            LeaveDistribution(in context, ref unit);
        }

        private static void LeaveDistribution(in ActivityContext context, ref UnitData unit)
        {
            if (context.World.Orders.IsLive(unit.Activity.Order))
            {
                context.World.WoodDistributions.Leave(context.World.Orders.Get(unit.Activity.Order).Distribution, unit.Activity.Other);
            }
        }

        private static WoodSourceKinds KindsOf(World world, EntityId target)
        {
            if (target.Kind != EntityKind.Scenery || !world.Entities.Scenery.IsAlive(target))
            {
                return WoodSourceKinds.Both;
            }

            SceneryRoles roles = world.Definitions.Scenery(world.Entities.Scenery.Get(target).Definition).Roles;
            return (roles & SceneryRoles.Pile) != 0 ? WoodSourceKinds.Piles : (roles & SceneryRoles.Tree) != 0 ? WoodSourceKinds.Trees : WoodSourceKinds.Both;
        }
    }
}
