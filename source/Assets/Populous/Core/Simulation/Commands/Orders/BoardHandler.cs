using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.board</c>: one <c>Board</c> order on a live vehicle, given to the subject's units (every follower
    /// type); each walks to it and gets on while it has seats (the others are refused there). Rejected when the vehicle is
    /// gone, out of service, or driven by another tribe.
    /// </summary>
    public sealed class BoardHandler : CommandHandler<BoardCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.board";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;
        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in BoardCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in BoardCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in BoardCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed))
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (!IsTarget(context.World, command.Source, tribe))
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
        protected override void Apply(in BoardCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            WorldCoordAt(world, command.Source, out Core.Spatial.WorldCoord at);
            OrderHandle board = world.Orders.Create(OrderRecord.Create(OrderKind.Board, command.Flags, tribe, at, command.Source, context.Tick));
            int taken = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), board, command.Flags,
                context.Tick, context.Events);
            world.Orders.ReleaseIfUnreferenced(board);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Board, at, taken));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }

        /// <summary>
        /// True when <paramref name="tribe"/> may order people onto <paramref name="vehicle"/>: alive, in service, and empty or
        /// driven by the tribe (the seats are checked at the vehicle).
        /// </summary>
        public static bool IsTarget(World world, EntityId vehicle, TribeId tribe)
        {
            EntityPool<VehicleData> vehicles = world.Entities.Vehicles;
            if (vehicle.Kind != EntityKind.Vehicle || !vehicles.IsAlive(vehicle) || vehicles.IsDestroyRequested(vehicle))
            {
                return false;
            }

            ref readonly VehicleData data = ref vehicles.ReadAtSlot(vehicle.Index);
            if ((data.Flags & Vehicles.VehicleFlags.OutOfService) != 0)
            {
                return false;
            }

            if (data.Riders == 0)
            {
                return true;
            }

            EntityId driver = world.Crew.Driver(vehicle.Index);
            return world.Entities.Units.IsAlive(driver) && world.Entities.Units.Get(driver).Owner == tribe;
        }

        /// <summary>
        /// True when the selected units of <paramref name="tribe"/> may get on <paramref name="vehicle"/> now (the board cursor):
        /// <see cref="IsTarget"/>, a free seat, usable where it stands (<see cref="Vehicles.VehicleCrew.IsUsable"/>: a boat on a
        /// coast cell, not stranded, not under way), and at least one selected unit on foot whose land region holds the spot it
        /// boards from (an island apart cannot reach it). No selection: the vehicle's own state only.
        /// </summary>
        public static bool CanBoardNow(World world, EntityId vehicle, TribeId tribe)
        {
            if (!IsTarget(world, vehicle, tribe))
            {
                return false;
            }

            ref readonly VehicleData data = ref world.Entities.Vehicles.ReadAtSlot(vehicle.Index);
            if (data.Riders >= world.Definitions.Vehicle(data.Definition).Capacity || !Vehicles.VehicleCrew.IsUsable(world, in data))
            {
                return false;
            }

            Navigation.NavLayer land = world.Navigation.ById("land");
            int goal = world.Navigation.Metrics.NodeOf(Behaviours.Activities.BoardActivity.Goal(world, vehicle));
            int spot = land != null && land.Grid.IsUsable(goal) ? land.Regions.RegionOf(goal) : -1;
            bool anySelected = false;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.AtSlot(slot);
                if (!unit.Selected || unit.Owner != tribe || unit.InVehicle)
                {
                    continue;
                }

                anySelected = true;
                if (spot < 0 || land.Regions.RegionOf(world.Navigation.Metrics.NodeOf(unit.Transform.Position)) == spot)
                {
                    return true;
                }
            }

            return !anySelected;
        }

        private static void WorldCoordAt(World world, EntityId vehicle, out Core.Spatial.WorldCoord at) =>
            at = world.Entities.Vehicles.ReadAtSlot(vehicle.Index).Transform.Position;
    }
}
