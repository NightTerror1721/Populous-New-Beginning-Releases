using System;
using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;
using Populous.Simulation.Events;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// Gives one shared order to each unit of a subject (plan F8.3, D7, D8, D29). A plain order replaces the unit's queue
    /// and its running activity ends at once, so the unit starts now; with <see cref="OrderFlags.Queue"/> the order is
    /// appended, and starts now only when the queue was empty. Refusals are reported per unit with <c>order.refused</c>:
    /// a full queue, a listed unit of another tribe, an order kind with no activity. No allocation.
    /// </summary>
    public static class OrderIssue
    {
        /// <summary>Issues <paramref name="order"/>; returns how many units took it.</summary>
        public static int Issue(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed, OrderHandle order,
            OrderFlags flags, long tick, ISimEventWriter events = null)
        {
            var none = new NoVisitor();
            return Issue(world, tribe, subject, listed, order, flags, tick, events, ref none);
        }

        /// <summary>
        /// Issues <paramref name="order"/>; <paramref name="started"/> visits each unit whose order became current now
        /// (after its activity started). Returns how many units took it (started or queued).
        /// </summary>
        public static int Issue<TVisitor>(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed, OrderHandle order,
            OrderFlags flags, long tick, ISimEventWriter events, ref TVisitor started) where TVisitor : struct, IOrderUnitVisitor
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            ISimEventWriter writer = events ?? NullEventWriter.Instance;
            OrderKind kind = world.Orders.Get(order).Kind;
            if (subject == OrderSubject.Listed)
            {
                ReportForeign(world, tribe, listed, kind, tick, writer);
            }

            var issuer = new Issuer<TVisitor>(world, order, kind, flags, tick, writer, started);
            OrderSubjects.ForEach(world, tribe, subject, listed, ref issuer);
            started = issuer.Started;
            return issuer.Taken;
        }

        // Listed ids of live units of another tribe (each once): the subject walk skips them silently.
        private static void ReportForeign(World world, TribeId tribe, ReadOnlySpan<EntityId> listed, OrderKind kind, long tick, ISimEventWriter events)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int i = 0; i < listed.Length; i++)
            {
                EntityId id = listed[i];
                if (id.Kind != EntityKind.Unit || !units.IsAlive(id) || units.IsDestroyRequested(id) || units.Get(id).Owner == tribe)
                {
                    continue;
                }

                bool earlier = false;
                for (int j = 0; j < i && !earlier; j++)
                {
                    earlier = listed[j] == id;
                }

                if (!earlier)
                {
                    events.Emit(OrderRefusedEvent.Create(tick, id, kind, OrderRefusal.NotOwned));
                }
            }
        }

        /// <summary>
        /// Gives <paramref name="order"/> to one unit: refused (and reported) when it is dead, no activity carries its kind or
        /// a queued order finds the queue full; else replaces the queue and starts now, or is appended.
        /// </summary>
        public static OrderRefusal IssueOne(World world, EntityId id, ref UnitData unit, OrderHandle order, OrderKind kind, bool queue, long tick,
            ISimEventWriter events, out bool startedNow)
        {
            startedNow = false;
            ISimEventWriter writer = events ?? NullEventWriter.Instance;
            if (!LifeMachine.CanTakeOrders(in unit))
            {
                writer.Emit(OrderRefusedEvent.Create(tick, id, kind, OrderRefusal.Dead));
                return OrderRefusal.Dead; // dying, a corpse or out of life in the air: no one controls it
            }

            ActivityKind activity = ActivitySelector.ForUnitOrder(in unit, kind);
            if (activity.IsNone || !world.Activities.Contains(activity))
            {
                writer.Emit(OrderRefusedEvent.Create(tick, id, kind, OrderRefusal.Unsupported));
                return OrderRefusal.Unsupported;
            }

            OrderQueues queues = world.OrderQueues;
            int slot = id.Index;
            if (queue && queues.Count(slot) > 0)
            {
                if (queues.Enqueue(slot, order))
                {
                    return OrderRefusal.None;
                }

                writer.Emit(OrderRefusedEvent.Create(tick, id, kind, OrderRefusal.QueueFull));
                return OrderRefusal.QueueFull;
            }

            if (RaisesStartSite(world, slot, in unit))
            {
                // The shaman's level-start order (walk to the site centre, raise it, 8 pillars) always runs to its end: it stays
                // first, and the new order (the player's or the computer's, a cast included) replaces what waits behind it.
                while (queues.Count(slot) > 1)
                {
                    queues.RemoveLast(slot);
                }

                if (queues.Enqueue(slot, order))
                {
                    return OrderRefusal.None;
                }

                writer.Emit(OrderRefusedEvent.Create(tick, id, kind, OrderRefusal.QueueFull));
                return OrderRefusal.QueueFull;
            }

            queues.Replace(slot, order);
            if (RunsNoCommand(unit.Activity.Kind))
            {
                return OrderRefusal.None; // queued: it starts when the state ends (F11.11, F11.12)
            }

            if (unit.Activity.Kind == ActivityKinds.Fight && kind != OrderKind.Cast)
            {
                // Queued: a person in a fight or a pre-fight keeps fighting and takes the order when the fight ends (and 16).
                // An order no longer pulls it out of the fight, to be caught again. A cast is the exception: action 0x6e puts
                // the shaman in state 38 whatever she does.
                return OrderRefusal.None;
            }

            ActivityContext c = ActivityContext.For(world, id, tick, writer);
            ActivityMachine.Change(in c, ref unit, activity, order, ActivityExit.Replaced);
            startedNow = true;
            return OrderRefusal.None;
        }

        /// <summary>True while the shaman runs her level-start site order (MoveSite, auto: <see cref="Tribes.ShamanInitialOrder"/>).</summary>
        public static bool RaisesStartSite(World world, int slot, in UnitData unit)
        {
            OrderHandle current = unit.Activity.Order;
            if (unit.Activity.Kind != ActivityKinds.MoveSite || current.IsNone || world.OrderQueues.Current(slot) != current
                || !world.Orders.IsLive(current))
            {
                return false;
            }

            return (world.Orders.Get(current).Flags & OrderFlags.Auto) != 0;
        }

        /// <summary>
        /// True while <paramref name="kind"/> runs no command: an order given meanwhile waits in the queue and starts when the
        /// state ends. An order (the computer's too) no longer pulls a drowning person out of the sea state to start it again
        /// from the sea floor every turn, nor a held one out of the hunter's hand. State 39 ARMAGEDDON_ATTACK_READY too: the
        /// mode moves Armageddon's fighters, nobody else.
        /// </summary>
        public static bool RunsNoCommand(ActivityKind kind) =>
            kind == ActivityKinds.Imprisoned || kind == ActivityKinds.VictoryDance || kind == ActivityKinds.Drowning || kind == ActivityKinds.Held
            || kind == ActivityKinds.ArmageddonReady;

        private struct Issuer<TVisitor> : IOrderUnitVisitor where TVisitor : struct, IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly OrderHandle _order;
            private readonly OrderKind _kind;
            private readonly bool _queue;
            private readonly long _tick;
            private readonly ISimEventWriter _events;

            public Issuer(World world, OrderHandle order, OrderKind kind, OrderFlags flags, long tick, ISimEventWriter events, TVisitor started)
            {
                _world = world;
                _order = order;
                _kind = kind;
                _queue = (flags & OrderFlags.Queue) != 0;
                _tick = tick;
                _events = events;
                Started = started;
                Taken = 0;
            }

            public TVisitor Started;

            public int Taken;

            public void Visit(EntityId id, ref UnitData unit)
            {
                // A person inside a building given an order comes out first (plan F9.16: occupants selected from the info popup
                // and sent somewhere).
                if (unit.InBuilding)
                {
                    Populous.Simulation.Buildings.HutOccupancy.Leave(_world, id, _tick, _events);
                }

                OrderRefusal refusal = IssueOne(_world, id, ref unit, _order, _kind, _queue, _tick, _events, out bool startedNow);
                if (refusal != OrderRefusal.None)
                {
                    return;
                }

                Taken++;
                if (startedNow)
                {
                    Started.Visit(id, ref unit);
                }
            }
        }

        private struct NoVisitor : IOrderUnitVisitor
        {
            public void Visit(EntityId id, ref UnitData unit)
            {
            }
        }
    }
}
