using Populous.Core.Identity;
using Populous.Simulation.Buildings;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Applies <c>debug.damage-building</c> (plan F9.11, cheat): <see cref="BuildingDamage.Apply"/>.</summary>
    public sealed class DebugDamageBuildingHandler : CommandHandler<DebugDamageBuildingCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "debug.damage-building";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugDamageBuildingCommand command, in CommandContext context) =>
            command.Points <= 0 ? CommandRejectReason.InvalidArguments
            : command.Target.Kind != EntityKind.Building || !context.World.Entities.Buildings.IsAlive(command.Target) ? CommandRejectReason.WrongTarget
            : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in DebugDamageBuildingCommand command, in CommandContext context) =>
            BuildingDamage.Apply(context.World, command.Target, command.Points);
    }
}
