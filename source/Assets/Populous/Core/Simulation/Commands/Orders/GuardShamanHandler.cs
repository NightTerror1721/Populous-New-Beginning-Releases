using System;
using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.guard-shaman</c> (the original net action 0x82): the tribe's living shaman is needed. Every selected
    /// follower but her drops its orders for one shared <c>GuardShaman</c> order on her (deselected unless the order keeps the
    /// selection); with nobody selected besides her, every follower whose current order guards her stops it and goes idle.
    /// </summary>
    public sealed class GuardShamanHandler : CommandHandler<GuardShamanCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.guard-shaman";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection;

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GuardShamanCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Subject != OrderSubject.Selection || (command.Flags & ~KnownFlags) != 0)
            {
                return CommandRejectReason.InvalidArguments;
            }

            // Her guards could not follow her (aboard, dying): rejected so the selection keeps its orders.
            return Behaviours.Activities.GuardShamanActivity.TryGoal(context.World, context.World.ShamanLife.ShamanOf(tribe), out _)
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in GuardShamanCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            var count = new Counter(shaman);
            OrderSubjects.ForEach(world, tribe, command.Subject, ReadOnlySpan<EntityId>.Empty, ref count);
            if (count.Others == 0)
            {
                StopGuards(world, tribe, context.Tick, context.Events);
                return;
            }

            ref UnitData her = ref world.Entities.Units.Get(shaman);
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.GuardShaman, command.Flags, tribe, her.Transform.Position, shaman,
                context.Tick));
            var issuer = new Issuer(world, shaman, order, context.Tick, context.Events);
            OrderSubjects.ForEach(world, tribe, command.Subject, ReadOnlySpan<EntityId>.Empty, ref issuer);
            world.Orders.ReleaseIfUnreferenced(order);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.GuardShaman, her.Transform.Position, issuer.Taken));
            if ((command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }

        private static void StopGuards(World world, TribeId tribe, long tick, ISimEventWriter events)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            OrderQueues queues = world.OrderQueues;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot) || queues.Count(slot) == 0)
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner != tribe || world.Orders.Get(queues.Current(slot)).Kind != OrderKind.GuardShaman
                    || ActivityMachine.IsLocked(in unit))
                {
                    continue; // a held person's waiting guard order stays until the hand lets it go
                }

                EntityId id = units.IdAt(slot);
                queues.Clear(slot);
                ActivityContext c = ActivityContext.For(world, id, tick, events);
                ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);
                MovementOrders.Stop(world, id, tick); // idle on the spot, not on to her old position
            }
        }

        private struct Counter : IOrderUnitVisitor
        {
            private readonly EntityId _shaman;
            public int Others;

            public Counter(EntityId shaman)
            {
                _shaman = shaman;
                Others = 0;
            }

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (id != _shaman)
                {
                    Others++;
                }
            }
        }

        private struct Issuer : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly EntityId _shaman;
            private readonly OrderHandle _order;
            private readonly long _tick;
            private readonly ISimEventWriter _events;
            public int Taken;

            public Issuer(World world, EntityId shaman, OrderHandle order, long tick, ISimEventWriter events)
            {
                _world = world;
                _shaman = shaman;
                _order = order;
                _tick = tick;
                _events = events;
                Taken = 0;
            }

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (id != _shaman
                    && OrderIssue.IssueOne(_world, id, ref unit, _order, OrderKind.GuardShaman, false, _tick, _events, out _) == OrderRefusal.None)
                {
                    Taken++;
                }
            }
        }
    }
}
