using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Visibility;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Applies <see cref="DebugFogCommand"/> to the match's fog of war (cheat, plan F13.12 A.8).</summary>
    public sealed class DebugFogHandler : CommandHandler<DebugFogCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "debug.fog";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugFogCommand command, in CommandContext context)
        {
            if (command.Action < DebugFogCommand.RevealAll || command.Action > DebugFogCommand.Reveal)
            {
                return CommandRejectReason.InvalidArguments;
            }

            return context.World.Visibility.Enabled ? CommandRejectReason.None : CommandRejectReason.NotAllowed;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugFogCommand command, in CommandContext context)
        {
            VisibilityLayer layer = context.World.Visibility;
            if (command.Action == DebugFogCommand.Reveal)
            {
                byte tribes = command.Tribe.IsNeutral ? byte.MaxValue : (byte)(1 << command.Tribe.Index);
                layer.Reveal(tribes, layer.Metrics.WrapCell(command.CellX, command.CellZ), command.Radius, forever: true);
                return;
            }

            for (int i = 0; i < TribeId.MaxTribes; i++)
            {
                TribeId tribe = TribeId.FromIndex(i);
                if (!command.Tribe.IsNeutral && tribe != command.Tribe)
                {
                    continue;
                }

                if (command.Action == DebugFogCommand.RevealAll)
                {
                    layer.RevealAll(tribe);
                }
                else
                {
                    layer.HideAll(tribe);
                }
            }
        }
    }
}
