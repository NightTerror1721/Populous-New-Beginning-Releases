using Populous.Simulation.Movement;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Applies <see cref="DebugPushCommand"/> through <see cref="MoverPush"/> (cheat, plan F7.13).</summary>
    public sealed class DebugPushHandler : CommandHandler<DebugPushCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "debug.push";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugPushCommand command, in CommandContext context) =>
            context.World.Movers.TryGet(command.Target, out _, out _) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;

        /// <inheritdoc />
        protected override void Apply(in DebugPushCommand command, in CommandContext context) =>
            MoverPush.Apply(context.World, command.Target, command.VelocityX, command.VelocityY, command.VelocityZ);
    }
}