using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// <c>units.activities</c> (plan F8, D1, D4): runs every tick right after the commands, in slot order, for the units
    /// whose own turn is this tick. A unit with no activity gets one from the <see cref="ActivitySelector"/>, then its
    /// handler runs one turn; an activity that ends completes its order and hands over to the next one at once (entered,
    /// run on the unit's next turn). A unit standing in the sea starts drowning first
    /// (<see cref="Activities.DrowningActivity.ShouldDrown"/>). No allocation.
    /// </summary>
    public sealed class ActivitySystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "units.activities";

        private readonly World _world;
        private readonly ActivityRegistry _registry;
        private readonly ActivitySelector _selector;
        private readonly SearchBudget _budget;

        /// <summary>Activities of the units of <paramref name="world"/>.</summary>
        public ActivitySystem(World world, ActivityRegistry registry, ActivitySelector selector, SearchBudget budget)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _selector = selector ?? throw new ArgumentNullException(nameof(selector));
            _budget = budget ?? throw new ArgumentNullException(nameof(budget));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            _budget.Reset();
            EntityPool<UnitData> units = _world.Entities.Units;
            _world.Entities.RebuildTribePresence();
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            long tick = context.Tick;
            Diagnostics.ISimProbe probe = _world.Probe;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (!UnitTurn.IsTurnTick(tick, unit.TurnSeed, ticksPerTurn))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                if (units.IsDestroyRequested(id) || unit.Life == Populous.Simulation.Units.UnitLife.Dying)
                {
                    continue;
                }

                if (probe == null)
                {
                    TurnOf(ref unit, id, slot, tick, ticksPerTurn, context, null);
                }
                else
                {
                    probe.Enter(Diagnostics.ProbeSections.UnitTurn);
                    TurnOf(ref unit, id, slot, tick, ticksPerTurn, context, probe);
                    probe.Exit(Diagnostics.ProbeSections.UnitTurn);
                }
            }
        }

        // One unit's turn (the probe, when attached, times its sections).
        private void TurnOf(ref UnitData unit, EntityId id, int slot, long tick, int ticksPerTurn, SimContext context, Diagnostics.ISimProbe probe)
        {
            EntityPool<UnitData> units = _world.Entities.Units;
            long turn = UnitTurn.TurnIndex(tick, unit.TurnSeed, ticksPerTurn);
            var c = new ActivityContext(_world, id, slot, tick, ticksPerTurn, turn, context.Events, _budget);
            if (BodyMachine.TakeRecovered(ref unit.Movement))
            {
                probe?.Enter(Diagnostics.ProbeSections.Recovered);
                // Back on its feet (in the move update): the type's default state, i.e. its current order again from the start,
                // or idle. Before the drowning check, as in the original's update order.
                ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);

                // A ranged unit shot while idle shoots back now (F11.7).
                Combat.ReturnFire.Landed(in c, ref unit);
                probe?.Exit(Diagnostics.ProbeSections.Recovered);
            }

            // A ranged unit's recharge, asleep or not.
            if (unit.ShotRecharge != 0)
            {
                probe?.Enter(Diagnostics.ProbeSections.Recharge);
                Combat.RangedAttack.Recharge(ref unit, turn);
                probe?.Exit(Diagnostics.ProbeSections.Recharge);
            }

            // A spy's disguise: its delay, the same-cell and the drum-tower checks, asleep or not.
            probe?.Enter(Diagnostics.ProbeSections.Disguise);
            if (!unit.DisguisedAs.IsNeutral || Combat.Disguise.CanDisguise(_world, in unit))
            {
                Combat.Disguise.Turn(in c, ref unit);
            }

            probe?.Exit(Diagnostics.ProbeSections.Disguise);

            // In the sea it drowns, asleep or not.
            probe?.Enter(Diagnostics.ProbeSections.Drowning);
            if (Activities.DrowningActivity.ShouldDrown(_world, id, ref unit) && Activities.DrowningActivity.Begin(_world, id))
            {
                unit = ref units.AtSlot(slot);
            }

            probe?.Exit(Diagnostics.ProbeSections.Drowning);

            // Enemies near: an automatic attack order (F11.4, the tail of the original's person update), asleep or not.
            probe?.Enter(Diagnostics.ProbeSections.AutoGuard);
            Combat.AutoGuard.Check(in c, ref unit);
            probe?.Exit(Diagnostics.ProbeSections.AutoGuard);

            // Waited long enough with no order: the converted walk home, braves go to build (run on every turn).
            if (unit.GoesHome || (unit.IdleDueTurn != 0 && turn >= unit.IdleDueTurn))
            {
                Populous.Simulation.Units.IdleTasks.Check(in c, ref unit);
            }

            if (unit.Movement.Status == MoveStatus.Unreachable && !unit.InBuilding && !unit.InVehicle)
            {
                // Ordered where it cannot walk: it stands, its order waits, and it wears down (the original state 33).
                Populous.Simulation.Units.NavFailed.Turn(in c, ref unit);
                return;
            }

            if (turn < unit.Activity.SleepUntilTurn)
            {
                return; // asleep (D32)
            }

            if (Populous.Simulation.Units.NavFailed.WatchStall(in c, ref unit))
            {
                return; // stuck too long trying to get somewhere: it stands lost from now on
            }

            if (unit.Activity.Kind.IsNone)
            {
                probe?.Enter(Diagnostics.ProbeSections.Select);
                Begin(in c, ref unit);
                probe?.Exit(Diagnostics.ProbeSections.Select);
                if (unit.Activity.Kind.IsNone)
                {
                    return;
                }
            }

            int handler = Diagnostics.ProbeSections.HandlerBase + unit.Activity.Kind.Value;
            bool timed = probe != null && handler < Diagnostics.ProbeSections.Count;
            if (timed)
            {
                probe.Enter(handler);
            }

            ActivityResult result = _registry.Get(unit.Activity.Kind).Turn(in c, ref unit);
            if (timed)
            {
                probe.Exit(handler);
            }

            if (result != ActivityResult.Continue)
            {
                probe?.Enter(Diagnostics.ProbeSections.Finish);
                Finish(in c, ref unit, result);
                probe?.Exit(Diagnostics.ProbeSections.Finish);
            }

            // The shaman draws worshippers on her own turn, whatever she is doing (D11).
            if (_world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
            {
                probe?.Enter(Diagnostics.ProbeSections.Worshippers);
                Worshippers.Draw(in c, in unit, _world.Definitions.Source.Behaviour.Worship);
                probe?.Exit(Diagnostics.ProbeSections.Worshippers);
            }
        }

        // The activity ended: its order is completed (order.completed), and the next order or the idle activity starts now.
        // With no order left the unit waits where the finished order's kind says (D9): at its point when it was done, else
        // where it stands.
        private void Finish(in ActivityContext c, ref UnitData unit, ActivityResult result)
        {
            OrderHandle order = unit.Activity.Order;
            WorldCoord waitAt = unit.Transform.Position;
            OrderQueues queues = _world.OrderQueues;
            ActivityMachine.End(in c, ref unit, ActivityExit.Finished);
            if (!order.IsNone && queues.Current(c.Slot) == order)
            {
                OrderRecord record = _world.Orders.Get(order);
                if (result == ActivityResult.Done && WaitsAtPoint(record.Kind))
                {
                    waitAt = record.Point;
                }

                if (result == ActivityResult.Done && queues.IsRepeating(c.Slot) && queues.Count(c.Slot) > 1
                    && (record.Flags & (OrderFlags.Auto | OrderFlags.Interrupt)) == 0)
                {
                    // A looping queue keeps the player's done order at its back (plan F13.8); the game's interrupts leave.
                    queues.CycleCurrent(c.Slot);
                }
                else
                {
                    queues.CompleteCurrent(c.Slot);
                }

                c.Events.Emit(OrderCompletedEvent.Create(c.Tick, c.Id, record.Kind, result == ActivityResult.Done));
                if (result == ActivityResult.Done && record.Kind == OrderKind.Move && queues.Count(c.Slot) == 0 && !unit.InVehicle
                    && _world.Definitions.Unit(unit.Definition).Combat.Has(CombatFlags.Preaches))
                {
                    // A preacher that arrives with nothing else to do preaches where it stands (in the original:
                    // RELIGIOUS_PREACH 17 at the goal).
                    OrderHandle preach = _world.Orders.Create(OrderRecord.Create(OrderKind.Preach, OrderFlags.None, unit.Owner,
                        unit.Transform.Position, EntityId.None, c.Tick));
                    queues.Enqueue(c.Slot, preach);
                    _world.Orders.ReleaseIfUnreferenced(preach);
                }
            }

            Begin(in c, ref unit);
            if (unit.Activity.Order.IsNone && !order.IsNone)
            {
                unit.Activity.Point = waitAt;
            }
        }

        private bool WaitsAtPoint(OrderKind kind)
        {
            OrderRules rules = _world.Entities.Definitions.Source.Behaviour.Orders;
            WaitWhenDone waits = kind == OrderKind.Move ? rules.MoveWaits : kind == OrderKind.GatherWood ? rules.GatherWoodWaits : rules.DropWoodWaits;
            return waits == WaitWhenDone.OrderPoint;
        }

        private void Begin(in ActivityContext c, ref UnitData unit)
        {
            ActivityKind next = _selector.Choose(in c, in unit, out OrderHandle order);
            ActivityMachine.Change(in c, ref unit, next, order, ActivityExit.Finished);
        }
    }
}
