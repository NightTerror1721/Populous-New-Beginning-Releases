using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handler of <see cref="DropWoodCommand"/> (plan F8.5): one shared drop-wood record through the units' queues.</summary>
    public sealed class DropWoodHandler : CommandHandler<DropWoodCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.drop-wood";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DropWoodCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments;

        /// <inheritdoc />
        protected override void Apply(in DropWoodCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DropWoodCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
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
        protected override void Apply(in DropWoodCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.DropWood, command.Flags, tribe, default, EntityId.None, context.Tick));
            int count = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), order, command.Flags, context.Tick,
                context.Events);
            world.Orders.ReleaseIfUnreferenced(order);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.DropWood, default, count));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }
    }
}
