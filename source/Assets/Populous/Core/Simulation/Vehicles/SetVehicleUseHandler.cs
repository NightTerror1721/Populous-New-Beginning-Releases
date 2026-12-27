using Populous.Data.Definitions;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Vehicles
{
    /// <summary>Handles <see cref="SetVehicleUseCommand"/>: a known mode for a playable acting tribe.</summary>
    public sealed class SetVehicleUseHandler : CommandHandler<SetVehicleUseCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "tribe.vehicle-use";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetVehicleUseCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Use.HasValue && command.Use.Value > VehicleUse.Smart ? CommandRejectReason.InvalidArguments : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in SetVehicleUseCommand command, in CommandContext context) =>
            context.World.Tribes.SetVehicleUse(context.Origin.Tribe, command.Use);
    }
}
