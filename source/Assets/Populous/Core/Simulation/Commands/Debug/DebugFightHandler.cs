namespace Populous.Simulation.Commands.Debug
{
    /// <summary><c>combat.fight</c>: the attacker starts a fight with the target (a cheat; plan F11.3).</summary>
    public sealed class DebugFightHandler : CommandHandler<DebugFightCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "combat.fight";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugFightCommand command, in CommandContext context) =>
            context.World.FightStarter.CanFight(command.Attacker) && context.World.FightStarter.CanFight(command.Target)
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;

        /// <inheritdoc />
        protected override void Apply(in DebugFightCommand command, in CommandContext context) =>
            context.World.FightStarter.Start(command.Attacker, command.Target, command.Mode);
    }
}
