using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Buildings
{
    /// <summary>Handles <see cref="SetTrainingCommand"/>.</summary>
    public sealed class SetTrainingHandler : CommandHandler<SetTrainingCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "tribe.training";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetTrainingCommand command, in CommandContext context) =>
            SelectionCommandFields.TryActingTribe(context, out _) ? CommandRejectReason.None : CommandRejectReason.NotAllowed;

        /// <inheritdoc />
        protected override void Apply(in SetTrainingCommand command, in CommandContext context) =>
            context.World.Tribes[context.Origin.Tribe].TrainingOff = !command.On;
    }
}
