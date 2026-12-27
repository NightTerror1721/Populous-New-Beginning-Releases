using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>fetch-wood</c>: a builder's wood loop for the consumer <see cref="UnitActivity.Other"/>. Every
    /// <c>fetchSearchEveryTurns</c> it asks the consumer's shared <see cref="WoodSearches"/>; found → reserve, walk (giving up
    /// after <c>fetchGotoTimeoutTurns</c> and walking back), chop, carry to the entrance, wait <c>fetchHandOverTurns</c>, hand
    /// everything over, again while the consumer needs wood. Nothing found: the consumer is flagged "no wood"
    /// (<c>wood.not-found</c>) and the unit wanders around it. Started by <see cref="Start"/> (F9.4's build order; F8's
    /// <c>debug.fetch-wood</c>).
    /// </summary>
    public sealed class FetchWoodActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Walking to the consumer's entrance.</summary>
        public const byte ToEntranceStep = 0;

        /// <summary>Asking the consumer's wood search.</summary>
        public const byte SearchStep = 1;

        /// <summary>Walking to the reserved source; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte ToSourceStep = 2;

        /// <summary>Chopping.</summary>
        public const byte ChopStep = 3;

        /// <summary>At the entrance, about to hand the wood over; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte HandOverStep = 5;

        /// <summary>No wood found: wandering around the consumer.</summary>
        public const byte WanderStep = 6;

        /// <summary>Walking back toward the consumer after a timeout.</summary>
        public const byte ReturnStep = 7;

        /// <summary>From the entrance to the hand-over point (a plan's centre, inside a building: straight through its wall).</summary>
        public const byte HandOverWalkStep = 8;

        private const int WanderLegTurns = 32;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.FetchWood;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <summary>Starts the loop of the unit for <paramref name="consumer"/> (after a change to this activity).</summary>
        public static void Start(in ActivityContext context, ref UnitData unit, EntityId consumer)
        {
            unit.Activity.Other = consumer;
            unit.Activity.Step = ToEntranceStep;
            if (context.World.WoodConsumers.TryGetInfo(consumer, out WoodConsumerInfo info))
            {
                unit.Activity.Point = info.Entrance;
                MovementOrders.Begin(context.World, context.Id, info.Entrance, context.Tick, exact: true);
            }
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WoodRules rules = world.Definitions.Source.Behaviour.Wood;
            ref UnitActivity a = ref unit.Activity;
            IWoodConsumers consumers = world.WoodConsumers;
            if (!consumers.TryGetInfo(a.Other, out WoodConsumerInfo info))
            {
                return ActivityResult.Done;
            }

            switch (a.Step)
            {
                case ToEntranceStep:
                    if (unit.CarriedWood <= 0)
                    {
                        a.Step = SearchStep;
                        return ActivityResult.Continue;
                    }

                    if (WoodWork.Reached(in context, in unit, info.Entrance, rules))
                    {
                        if (info.HandOver != info.Entrance)
                        {
                            a.Step = HandOverWalkStep;
                            if (info.HandOverInside)
                            {
                                MovementOrders.BeginStraight(world, context.Id, info.HandOver, context.Tick);
                            }
                            else
                            {
                                MovementOrders.Begin(world, context.Id, info.HandOver, context.Tick, exact: true);
                            }

                            return ActivityResult.Continue;
                        }

                        IdleMoves.Stand(in context);
                        a.Step = HandOverStep;
                        a.Timer = (ushort)System.Math.Max(1, rules.FetchHandOverTurns);
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
                    }

                    return ActivityResult.Continue;

                case HandOverWalkStep:
                    if (unit.CarriedWood <= 0)
                    {
                        a.Step = SearchStep;
                    }
                    else if (WoodWork.Reached(in context, in unit, info.HandOver, rules) || !unit.Movement.IsMoving)
                    {
                        IdleMoves.Stand(in context);
                        a.Step = HandOverStep;
                        a.Timer = (ushort)System.Math.Max(1, rules.FetchHandOverTurns);
                    }

                    return ActivityResult.Continue;

                case SearchStep:
                    return Search(in context, ref unit, rules, in info);

                case ToSourceStep:
                    if (!Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
                    {
                        GiveUpSource(in context, ref unit, SearchStep);
                        return ActivityResult.Continue;
                    }

                    if (IdleMoves.CountDown(ref a.Timer))
                    {
                        GiveUpSource(in context, ref unit, ReturnStep);
                        MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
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
                    if (!Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
                    {
                        WoodWork.StopWorking(in context, ref unit);
                        GiveUpSource(in context, ref unit, SearchStep);
                        return ActivityResult.Continue;
                    }

                    if (WoodWork.ChopTurn(in context, a.Target, ref a.Timer))
                    {
                        Wood.Unreserve(world, a.Target);
                        int carry = world.Definitions.Unit(unit.Definition).WoodCarry;
                        int taken = WoodWork.EndChop(in context, ref unit, a.Target, Wood.KeepOf(world, unit.Owner, false));
                        consumers.AddIncoming(a.Other, taken - carry);
                        a.Target = EntityId.None;
                        a.Step = ToEntranceStep;
                        MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
                    }

                    return ActivityResult.Continue;

                case HandOverStep:
                    if (!IdleMoves.CountDown(ref a.Timer))
                    {
                        return ActivityResult.Continue;
                    }

                    int carried = unit.CarriedWood;
                    int delivered = consumers.Deliver(a.Other, unit.Owner, carried);
                    unit.CarriedWood -= delivered;
                    consumers.AddIncoming(a.Other, -carried);
                    if (delivered > 0)
                    {
                        context.Events.Emit(WoodEvents.Delivered(context.Tick, context.Id, a.Other, delivered));
                    }

                    if (consumers.FetchNeedOf(a.Other) <= 0 || OneTrip(context.World, a.Other))
                    {
                        return ActivityResult.Done;
                    }

                    a.Step = SearchStep;
                    return ActivityResult.Continue;

                case WanderStep:
                    if (context.Every(rules.FetchSearchEveryTurns))
                    {
                        a.Step = SearchStep;
                        return Search(in context, ref unit, rules, in info);
                    }

                    if (!IdleMoves.WithinBox(world, unit.Transform.Position, info.Entrance, rules.FetchWanderLeashUnits))
                    {
                        if (!unit.Movement.IsMoving)
                        {
                            MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
                        }
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        IdleMoves.RandomLeg(in context, ref unit, WanderLegTurns);
                    }

                    return ActivityResult.Continue;

                case ReturnStep:
                    if (IdleMoves.WithinBox(world, unit.Transform.Position, info.Entrance, rules.FetchReturnWithinUnits))
                    {
                        a.Step = SearchStep;
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        MovementOrders.Begin(world, context.Id, info.Entrance, context.Tick, exact: true);
                    }

                    return ActivityResult.Continue;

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
                context.World.WoodConsumers.AddIncoming(a.Other, -context.World.Definitions.Unit(unit.Definition).WoodCarry);
            }
            else if ((a.Step == ToEntranceStep || a.Step == HandOverWalkStep || a.Step == HandOverStep) && unit.CarriedWood > 0)
            {
                context.World.WoodConsumers.AddIncoming(a.Other, -unit.CarriedWood);
            }

            if (reason != ActivityExit.Destroyed)
            {
                WoodWork.StopWorking(in context, ref unit);
            }
        }

        private static ActivityResult Search(in ActivityContext context, ref UnitData unit, WoodRules rules, in WoodConsumerInfo info)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (world.WoodConsumers.FetchNeedOf(a.Other) <= 0)
            {
                return ActivityResult.Done;
            }

            // Every few turns, or the next turn after a search the tick's budget refused (SubTimer 1, D20).
            if (!context.Every(rules.FetchSearchEveryTurns) && a.SubTimer != 1)
            {
                return ActivityResult.Continue;
            }

            if (!context.Budget.TryTake())
            {
                a.SubTimer = 1;
                return ActivityResult.Continue;
            }

            a.SubTimer = 0;

            WoodSearches searches = world.WoodSearches;
            int search = searches.GetOrCreate(a.Other, unit.Owner, info.Entrance, world.Map.Metrics);
            searches.Step(search, world, world.Forest, world.Exploration, rules.FetchBlocksPerStep);
            if (searches.TryPick(search, world, out EntityId source) && Wood.Reserve(world, source))
            {
                world.WoodConsumers.SetNoWood(a.Other, false);
                world.WoodConsumers.AddIncoming(a.Other, world.Definitions.Unit(unit.Definition).WoodCarry);
                a.Target = source;
                a.Timer = (ushort)System.Math.Min(ushort.MaxValue, rules.FetchGotoTimeoutTurns);
                a.Step = ToSourceStep;
                WoodWork.WalkTo(in context, source);
                return ActivityResult.Continue;
            }

            if (searches.IsExhausted(search))
            {
                world.WoodConsumers.SetNoWood(a.Other, true);
                context.Events.Emit(WoodEvents.NotFound(context.Tick, context.Id, a.Other));
                searches.Restart(search); // the next search turn looks again (trees grow back, piles are dropped)
                a.Step = WanderStep;
                IdleMoves.RandomLeg(in context, ref unit, WanderLegTurns);
            }

            return ActivityResult.Continue;
        }

        private static void GiveUpSource(in ActivityContext context, ref UnitData unit, byte next)
        {
            ref UnitActivity a = ref unit.Activity;
            Wood.Unreserve(context.World, a.Target);
            context.World.WoodConsumers.AddIncoming(a.Other, -context.World.Definitions.Unit(unit.Definition).WoodCarry);
            a.Target = EntityId.None;
            a.Step = next;
        }

        // A vehicle hut's worker fetches one load a trip (so a lone worker hammers hutLoneFetchTurns again before its next
        // trip).
        private static bool OneTrip(World world, EntityId consumer) =>
            consumer.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(consumer)
            && world.Definitions.Building(world.Entities.Buildings.ReadAtSlot(consumer.Index).Definition).Definition.Makes != null;
    }
}
