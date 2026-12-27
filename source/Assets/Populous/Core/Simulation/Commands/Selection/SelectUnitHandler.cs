using Populous.Core.Identity;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Handler of <see cref="SelectUnitCommand"/>: the unit must be selectable for the acting tribe (its own, alive). A rider
    /// brings the other riders of its vehicle; a vehicle selects its riders (plan F12.1.3).
    /// </summary>
    public sealed class SelectUnitHandler : CommandHandler<SelectUnitCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.unit";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectUnitCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Mode > SelectionMode.Toggle)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (command.Unit.Kind == EntityKind.Vehicle)
            {
                return HasOwnRider(context.World, command.Unit, tribe) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
            }

            return context.World.Selection.IsSelectable(command.Unit, tribe) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in SelectUnitCommand command, in CommandContext context)
        {
            if (command.Unit.Kind == EntityKind.Vehicle)
            {
                context.World.Selection.SelectVehicle(context.Origin.Tribe, command.Unit, command.Mode);
                return;
            }

            context.World.Selection.Select(context.Origin.Tribe, command.Unit, command.Mode);
        }

        // True when the vehicle is alive and carries a rider the tribe may select.
        private static bool HasOwnRider(World world, EntityId vehicle, TribeId tribe)
        {
            if (!world.Entities.Vehicles.IsAlive(vehicle))
            {
                return false;
            }

            for (int seat = 0; seat < world.Crew.MaxSeats; seat++)
            {
                EntityId rider = world.Crew.At(vehicle.Index, seat);
                if (!rider.IsNone && world.Selection.IsSelectable(rider, tribe))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
