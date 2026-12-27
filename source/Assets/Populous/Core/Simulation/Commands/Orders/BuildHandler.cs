using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handler of <see cref="BuildCommand"/>. The target must be an own plan or building under construction. One shared build
    /// record goes to the braves; the others get one shared move to its door and an <c>order.refused</c>
    /// (<see cref="OrderRefusal.CannotBuild"/>). Then <c>order.issued</c>, and a selection order without
    /// <see cref="OrderFlags.KeepSelection"/> clears the selection. On an own building in dismantle mode the order is a
    /// dismantle order instead (<see cref="BuildingDismantle.Converts"/>).
    /// </summary>
    public sealed class BuildHandler : CommandHandler<BuildCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.build";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in BuildCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in BuildCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in BuildCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
            }

            EntityPool<BuildingData> buildings = context.World.Entities.Buildings;
            if (command.Source.Kind != EntityKind.Building || !buildings.IsAlive(command.Source))
            {
                return CommandRejectReason.WrongTarget;
            }

            ref BuildingData building = ref buildings.Get(command.Source);
            if (building.Owner != tribe
                || (!BuildingRepair.IsSite(context.World.Definitions, in building) && !BuildingDismantle.Converts(context.World, command.Source)))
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
        protected override void Apply(in BuildCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), command.Source, command.Flags, context.Tick, context.Events);
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }

        /// <summary>
        /// Gives the build (or dismantle) order on <paramref name="source"/> to the subject: braves build, the others walk to
        /// the door and are told why; then <c>order.issued</c>. Does not touch the selection. Returns how many build.
        /// The target must already be checked (own site, or own building in dismantle mode).
        /// </summary>
        public static int Issue(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed, EntityId source,
            OrderFlags flags, long tick, ISimEventWriter events)
        {
            BuildingPoints.DoorPoints(world.Entities, source, out WorldCoord door, out _);
            bool dismantle = BuildingDismantle.Converts(world, source);
            OrderKind kind = dismantle ? OrderKind.Dismantle : OrderKind.Build;
            WorldCoord point = dismantle ? BuildingDismantle.OrderPoint(world, source) : door;
            OrderHandle build = world.Orders.Create(OrderRecord.Create(kind, flags, tribe, point, source, tick));
            OrderHandle move = world.Orders.Create(OrderRecord.Create(OrderKind.Move, flags, tribe, door, EntityId.None, tick));
            var visitor = new Split(world, build, kind, move, (flags & OrderFlags.Queue) != 0, tick, events);
            OrderSubjects.ForEach(world, tribe, subject, listed, ref visitor);
            world.Orders.ReleaseIfUnreferenced(build);
            world.Orders.ReleaseIfUnreferenced(move);
            events?.Emit(OrderIssuedEvent.Create(tick, tribe, kind, door, visitor.Builders));
            return visitor.Builders;
        }

        // Braves build; the others walk to the door and are told why.
        private struct Split : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly OrderHandle _build;
            private readonly OrderKind _kind;
            private readonly OrderHandle _move;
            private readonly bool _queue;
            private readonly long _tick;
            private readonly ISimEventWriter _events;

            public Split(World world, OrderHandle build, OrderKind kind, OrderHandle move, bool queue, long tick, ISimEventWriter events)
            {
                _world = world;
                _build = build;
                _kind = kind;
                _move = move;
                _queue = queue;
                _tick = tick;
                _events = events;
                Builders = 0;
            }

            public int Builders;

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (_world.Definitions.Unit(unit.Definition).Role == UnitRole.Brave)
                {
                    if (OrderIssue.IssueOne(_world, id, ref unit, _build, _kind, _queue, _tick, _events, out _) == OrderRefusal.None)
                    {
                        Builders++;
                    }

                    return;
                }

                _events?.Emit(OrderRefusedEvent.Create(_tick, id, _kind, OrderRefusal.CannotBuild));
                OrderIssue.IssueOne(_world, id, ref unit, _move, OrderKind.Move, _queue, _tick, _events, out _);
            }
        }
    }
}
