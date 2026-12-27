using Populous.Simulation.Session;

namespace Populous.Simulation.Commands.Session
{
    /// <summary>Handler of <see cref="SetGameSpeedCommand"/>: 1 … 5 always, 6 … 33 only with cheats on.</summary>
    public sealed class SetGameSpeedHandler : CommandHandler<SetGameSpeedCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "session.speed";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override CommandScope Scope => CommandScope.Session;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetGameSpeedCommand command, in CommandContext context)
        {
            if (context.Session == null)
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Multiplier < GameSpeed.Normal || command.Multiplier > GameSpeed.MaxDebug)
            {
                return CommandRejectReason.InvalidArguments;
            }

            return command.Multiplier > GameSpeed.MaxNormal && !context.CheatsAllowed
                ? CommandRejectReason.CheatsDisabled
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in SetGameSpeedCommand command, in CommandContext context) =>
            context.Session.SetSpeed(new GameSpeed(command.Multiplier));
    }
}
