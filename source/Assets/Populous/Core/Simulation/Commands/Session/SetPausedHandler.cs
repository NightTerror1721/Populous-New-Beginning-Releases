namespace Populous.Simulation.Commands.Session
{
    /// <summary>Handler of <see cref="SetPausedCommand"/>.</summary>
    public sealed class SetPausedHandler : CommandHandler<SetPausedCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "session.pause";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override CommandScope Scope => CommandScope.Session;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetPausedCommand command, in CommandContext context) =>
            context.Session == null ? CommandRejectReason.NotAllowed : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in SetPausedCommand command, in CommandContext context) => context.Session.SetPaused(command.Paused);
    }
}
