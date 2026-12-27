using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handles <see cref="WorshipCommand"/> (the selection, or listed units for the AI and scripts).</summary>
    public sealed class WorshipHandler : CommandHandler<WorshipCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.worship";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in WorshipCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in WorshipCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in WorshipCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (!WorshipCommand.IsOpen(context.World, command.Site))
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
        protected override void Apply(in WorshipCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            Core.Spatial.WorldCoord at = context.World.EffectServices.PositionOf(command.Site, default);
            OrderHandle worship = world.Orders.Create(OrderRecord.Create(OrderKind.Worship, command.Flags, tribe, at, command.Site, context.Tick));
            int taken = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), worship, command.Flags,
                context.Tick, context.Events);
            world.Orders.ReleaseIfUnreferenced(worship);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Worship, at, taken));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }
    }
}
