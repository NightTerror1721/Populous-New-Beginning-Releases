using Populous.Simulation.Terrain;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Handler of <see cref="DebugRaiseLandCommand"/> (cheat). The terrain refresh of the same tick reports the change.</summary>
    public sealed class DebugRaiseLandHandler : CommandHandler<DebugRaiseLandCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "debug.raise-land";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugRaiseLandCommand command, in CommandContext context) =>
            command.Amount == 0 || command.Amount > DebugRaiseLandCommand.MaxAmount || command.Amount < -DebugRaiseLandCommand.MaxAmount
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in DebugRaiseLandCommand command, in CommandContext context)
        {
            HeightLayer heights = context.World.Map.Heights;
            int x = command.CellX;
            int z = command.CellZ;
            heights.Set(x, z, heights[x, z] + command.Amount);
            heights.Set(x + 1, z, heights[x + 1, z] + command.Amount);
            heights.Set(x, z + 1, heights[x, z + 1] + command.Amount);
            heights.Set(x + 1, z + 1, heights[x + 1, z + 1] + command.Amount);
        }
    }
}
