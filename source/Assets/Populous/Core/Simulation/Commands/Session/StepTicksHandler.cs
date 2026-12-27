namespace Populous.Simulation.Commands.Session
{
    /// <summary>Handler of <see cref="StepTicksCommand"/>.</summary>
    public sealed class StepTicksHandler : CommandHandler<StepTicksCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "session.step";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override CommandScope Scope => CommandScope.Session;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in StepTicksCommand command, in CommandContext context)
        {
            if (context.Session == null)
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Ticks < 1 || command.Ticks > StepTicksCommand.MaxTicks
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in StepTicksCommand command, in CommandContext context) => context.Session.Step(command.Ticks);
    }
}
