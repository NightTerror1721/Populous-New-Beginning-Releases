using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Commands;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>Handles <see cref="DebugBuildingCommand"/>.</summary>
    public sealed class DebugBuildingHandler : CommandHandler<DebugBuildingCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "debug.building";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugBuildingCommand command, in CommandContext context) =>
            context.Origin.Tribe.IsNeutral
            || ((command.Action == DebugBuildingAction.Grant || command.Action == DebugBuildingAction.Revoke)
                && command.Building >= context.World.Definitions.BuildingCount)
                ? CommandRejectReason.InvalidArguments : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in DebugBuildingCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            Tribes.TribeEconomy tribes = context.World.Tribes;
            switch (command.Action)
            {
                case DebugBuildingAction.Grant:
                    tribes.SetAvailable(tribe, DefinitionIndex.FromInt(command.Building), true);
                    break;
                case DebugBuildingAction.Revoke:
                    tribes.Revoke(tribe, DefinitionIndex.FromInt(command.Building));
                    break;
                default:
                    for (int b = 0; b < context.World.Definitions.BuildingCount; b++)
                    {
                        DefinitionIndex building = DefinitionIndex.FromInt(b);
                        if (command.Action == DebugBuildingAction.RevokeAll)
                        {
                            tribes.Revoke(tribe, building);
                        }
                        else if (!context.World.Definitions.Building(building).Has(BuildingRoles.LevelOnly))
                        {
                            tribes.SetAvailable(tribe, building, true);
                        }
                    }

                    break;
            }
        }
    }
}
