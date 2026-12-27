using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.guard</c>: one <c>Guard</c> order at the cell's centre for the subject's units, appended with the queue
    /// flag (a run of two or more becomes a patrol, <see cref="Behaviours.ActivitySelector.InGuardRun"/>). Rejected when the
    /// cell is not free for a post (water, a building or plan, blocking scenery).
    /// </summary>
    public sealed class GuardHandler : CommandHandler<GuardCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.guard";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GuardCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in GuardCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GuardCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            MapMetrics metrics = context.World.Map.Metrics;
            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed)
                || command.Cell.X < 0 || command.Cell.Z < 0 || command.Cell.X >= metrics.CellsPerSide || command.Cell.Z >= metrics.CellsPerSide)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (!context.World.Placement.IsFreeForPost(command.Cell))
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
        protected override void Apply(in GuardCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            WorldCoord point = world.Map.Metrics.CellCenter(command.Cell);
            OrderHandle guard = world.Orders.Create(OrderRecord.Create(OrderKind.Guard, command.Flags, tribe, point, EntityId.None, context.Tick));
            int taken = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), guard, command.Flags, context.Tick,
                context.Events);
            world.Orders.ReleaseIfUnreferenced(guard);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Guard, point, taken));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }
    }
}
