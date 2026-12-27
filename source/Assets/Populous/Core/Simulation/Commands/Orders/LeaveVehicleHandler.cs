using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>vehicle.leave</c> (the original action 96): the riders of the acting tribe's vehicle lose their orders;
    /// everyone gets off at once when the disembark point is valid, else as soon as it is (<see cref="VehicleFlags.LeaveAll"/>,
    /// carried out by <see cref="CrewSystem"/>); the driver alone (scripts) only where a disembark point exists now. Rejected
    /// when the vehicle is gone or empty, its driver is not of the acting tribe, or the driver alone has nowhere to land.
    /// </summary>
    public sealed class LeaveVehicleHandler : CommandHandler<LeaveVehicleCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "vehicle.leave";

        private readonly EntityId[] _riders = new EntityId[byte.MaxValue];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in LeaveVehicleCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            EntityPool<VehicleData> vehicles = context.World.Entities.Vehicles;
            if (command.Vehicle.Kind != EntityKind.Vehicle || !vehicles.IsAlive(command.Vehicle))
            {
                return CommandRejectReason.WrongTarget;
            }

            // The driver's real tribe gives the order (the vehicle's owner is the tribe he shows: a disguised spy's disguise).
            ref readonly VehicleData data = ref vehicles.ReadAtSlot(command.Vehicle.Index);
            EntityId driver = context.World.Crew.Driver(command.Vehicle.Index);
            if (data.Riders == 0 || !context.World.Entities.Units.IsAlive(driver) || context.World.Entities.Units.Get(driver).Owner != tribe)
            {
                return CommandRejectReason.WrongTarget;
            }

            // The driver alone gets off only where he can land (everyone waits for a valid point instead).
            return command.Everyone || DisembarkPoint.Find(context.World, in data, out _) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in LeaveVehicleCommand command, in CommandContext context)
        {
            World world = context.World;
            int count = world.Crew.RidersOf(command.Vehicle, _riders);
            for (int i = 0; i < count; i++)
            {
                if (!command.Everyone && i > 0)
                {
                    break;
                }

                EntityId id = _riders[i];
                ref UnitData rider = ref world.Entities.Units.Get(id);
                world.OrderQueues.Clear(id.Index);
                ActivityContext c = ActivityContext.For(world, id, context.Tick, context.Events);
                ActivityMachine.End(in c, ref rider, ActivityExit.Replaced);
            }

            ref VehicleData vehicle = ref world.Entities.Vehicles.Get(command.Vehicle);
            if (!command.Everyone)
            {
                if (DisembarkPoint.Find(world, in vehicle, out WorldCoord point))
                {
                    world.Crew.Leave(world, _riders[0], point, false, context.Tick, context.Events);
                }

                return;
            }

            vehicle.Flags |= VehicleFlags.LeaveAll;
        }
    }
}
