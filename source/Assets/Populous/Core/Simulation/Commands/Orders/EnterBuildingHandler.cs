using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.enter</c> (plan F9.9): one <c>EnterBuilding</c> order on an own finished building with a room, given to
    /// the subject's units; each walks to the door and goes in while there is room (the others are refused at the door).
    /// Rejected when the building is not the acting tribe's, not finished or has no room. On an own building in dismantle mode
    /// the order is a dismantle order instead (only braves carry it out).
    /// </summary>
    public sealed class EnterBuildingHandler : CommandHandler<EnterBuildingCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.enter";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in EnterBuildingCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in EnterBuildingCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in EnterBuildingCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
            }

            bool dismantle = BuildingDismantle.Converts(context.World, command.Source)
                && context.World.Entities.Buildings.Get(command.Source).Owner == tribe;
            if (!dismantle && !HutOccupancy.CanHold(context.World, command.Source, tribe))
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
        protected override void Apply(in EnterBuildingCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            BuildingPoints.DoorPoints(world.Entities, command.Source, out WorldCoord door, out _);
            bool dismantle = BuildingDismantle.Converts(world, command.Source);
            OrderKind kind = dismantle ? OrderKind.Dismantle : OrderKind.EnterBuilding;
            OrderHandle enter = world.Orders.Create(OrderRecord.Create(kind, command.Flags, tribe,
                dismantle ? BuildingDismantle.OrderPoint(world, command.Source) : door, command.Source, context.Tick));
            int taken = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), enter, command.Flags, context.Tick,
                context.Events);
            world.Orders.ReleaseIfUnreferenced(enter);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, kind, door, taken));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }
    }
}
