using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.dismantle</c>: turns the building's dismantle mode on or off (<see cref="BuildingDismantle.SetMode"/>).
    /// Its braves then carry it out a load at a time (<see cref="Behaviours.Activities.DismantleActivity"/>); the building is
    /// not taken apart by itself. Rejected for another tribe's building, a level-only one (vault, prison), or, turning it on,
    /// one that is not finished or under construction.
    /// </summary>
    public sealed class DismantleHandler : CommandHandler<DismantleCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.dismantle";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DismantleCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            EntityPool<BuildingData> buildings = context.World.Entities.Buildings;
            if (command.Building.Kind != EntityKind.Building || !buildings.IsAlive(command.Building) || buildings.IsDestroyRequested(command.Building))
            {
                return CommandRejectReason.WrongTarget;
            }

            ref BuildingData building = ref buildings.Get(command.Building);
            if (building.Owner != tribe || context.World.Definitions.Building(building.Definition).Has(BuildingRoles.LevelOnly))
            {
                return CommandRejectReason.WrongTarget;
            }

            return !command.On || building.Phase == BuildingPhase.Active || building.Phase == BuildingPhase.Construction
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DismantleCommand command, in CommandContext context) =>
            BuildingDismantle.SetMode(context.World, command.Building, command.On, context.Tick, context.Events);
    }
}
