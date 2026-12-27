using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Handler of <see cref="DebugSiteCommand"/> (cheat): calls the reincarnation site API like a script (plan F9.15).</summary>
    public sealed class DebugSiteHandler : CommandHandler<DebugSiteCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "debug.site";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugSiteCommand command, in CommandContext context)
        {
            if (command.Tribe.IsNeutral || command.Action < DebugSiteCommand.Create || command.Action > DebugSiteCommand.SwitchOn)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (command.Action >= DebugSiteCommand.SwitchOff)
            {
                return CommandRejectReason.None;
            }

            bool active = context.World.Sites[command.Tribe].Active;
            return command.Action == DebugSiteCommand.Create ? (active ? CommandRejectReason.WrongTarget : CommandRejectReason.None)
                : active ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugSiteCommand command, in CommandContext context)
        {
            ReincarnationSites sites = context.World.Sites;
            var centre = new CellCoord(command.CellX, command.CellZ);
            switch (command.Action)
            {
                case DebugSiteCommand.Create:
                    int height = command.Height >= 0
                        ? command.Height
                        : new TerrainSampler(context.World.Map).HeightAt(context.World.Map.Metrics.CellCenter(context.World.Map.Metrics.WrapCell(centre.X, centre.Z)));
                    sites.Create(command.Tribe, centre, height);
                    break;
                case DebugSiteCommand.Relocate:
                    sites.Relocate(command.Tribe, centre, command.Height);
                    break;
                case DebugSiteCommand.SwitchOff:
                case DebugSiteCommand.SwitchOn:
                    sites.SetEnabled(command.Tribe, command.Action == DebugSiteCommand.SwitchOn);
                    break;
                default:
                    sites.Remove(command.Tribe);
                    break;
            }
        }
    }
}
