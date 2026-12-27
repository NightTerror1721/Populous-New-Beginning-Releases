using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handler of <see cref="GatherWoodCommand"/> (plan F8.5, D14, D19, D29, Q2). The source must be a live tree or pile.
    /// One shared gather record (point = the source) goes to every unit that can carry wood; the others get one shared
    /// move to the source and an <c>order.refused</c> (<see cref="OrderRefusal.CannotCarryWood"/>). Then
    /// <c>order.issued</c> reports the gatherers, and a selection order without <see cref="OrderFlags.KeepSelection"/>
    /// clears the selection. When every unit is a spy the order is a burn instead (<see cref="SpyOrders"/>, plan F11.10).
    /// </summary>
    public sealed class GatherWoodHandler : CommandHandler<GatherWoodCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.gather-wood";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force | OrderFlags.KeepLastWood;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GatherWoodCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in GatherWoodCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GatherWoodCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (!Resources.Wood.IsSource(context.World, command.Source, Resources.WoodSourceKinds.Both))
            {
                return CommandRejectReason.WrongTarget;
            }

            int listed = command.Subject == OrderSubject.Listed ? UnitListBlob.Read(blob, _ids) : 0;
            if (listed < 0)
            {
                return CommandRejectReason.InvalidArguments;
            }

            return OrderSubjects.Count(context.World, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed)) > 0
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in GatherWoodCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            WorldCoord point = world.Entities.Scenery.Get(command.Source).Transform.Position;
            ReadOnlySpan<EntityId> units = new ReadOnlySpan<EntityId>(_ids, 0, listed);
            if (SpyOrders.AllSpies(world, tribe, command.Subject, units))
            {
                // Only spies: they burn it (in the original: command 13 SPY_BURN instead of 7).
                OrderHandle burn = world.Orders.Create(OrderRecord.Create(OrderKind.Burn, command.Flags, tribe, point, command.Source, context.Tick));
                int burners = OrderIssue.Issue(world, tribe, command.Subject, units, burn, command.Flags, context.Tick, context.Events);
                world.Orders.ReleaseIfUnreferenced(burn);
                context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Burn, point, burners));
                if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
                {
                    world.Selection.Clear(tribe);
                }

                return;
            }

            OrderHandle gather = world.Orders.Create(OrderRecord.Create(OrderKind.GatherWood, command.Flags, tribe, point, command.Source, context.Tick));
            OrderHandle move = world.Orders.Create(OrderRecord.Create(OrderKind.Move, command.Flags, tribe, point, EntityId.None, context.Tick));
            var visitor = new Split(world, gather, move, (command.Flags & OrderFlags.Queue) != 0, context.Tick, context.Events);
            OrderSubjects.ForEach(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), ref visitor);
            world.Orders.ReleaseIfUnreferenced(gather);
            world.Orders.ReleaseIfUnreferenced(move);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.GatherWood, point, visitor.Gatherers));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }

        // Carriers gather; the others walk to the source and are told why (D29).
        private struct Split : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly OrderHandle _gather;
            private readonly OrderHandle _move;
            private readonly bool _queue;
            private readonly long _tick;
            private readonly ISimEventWriter _events;

            public Split(World world, OrderHandle gather, OrderHandle move, bool queue, long tick, ISimEventWriter events)
            {
                _world = world;
                _gather = gather;
                _move = move;
                _queue = queue;
                _tick = tick;
                _events = events;
                Gatherers = 0;
            }

            public int Gatherers;

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (_world.Definitions.Unit(unit.Definition).WoodCarry > 0)
                {
                    if (OrderIssue.IssueOne(_world, id, ref unit, _gather, OrderKind.GatherWood, _queue, _tick, _events, out _) == OrderRefusal.None)
                    {
                        Gatherers++;
                    }

                    return;
                }

                _events?.Emit(OrderRefusedEvent.Create(_tick, id, OrderKind.GatherWood, OrderRefusal.CannotCarryWood));
                OrderIssue.IssueOne(_world, id, ref unit, _move, OrderKind.Move, _queue, _tick, _events, out _);
            }
        }
    }
}
