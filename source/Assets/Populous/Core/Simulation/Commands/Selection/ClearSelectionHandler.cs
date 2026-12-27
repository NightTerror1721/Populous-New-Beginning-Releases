namespace Populous.Simulation.Commands.Selection
{
    /// <summary>Handler of <see cref="ClearSelectionCommand"/>.</summary>
    public sealed class ClearSelectionHandler : CommandHandler<ClearSelectionCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.clear";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in ClearSelectionCommand command, in CommandContext context) =>
            SelectionCommandFields.TryActingTribe(context, out _) ? CommandRejectReason.None : CommandRejectReason.NotAllowed;

        /// <inheritdoc />
        protected override void Apply(in ClearSelectionCommand command, in CommandContext context) =>
            context.World.Selection.Clear(context.Origin.Tribe);
    }
}
