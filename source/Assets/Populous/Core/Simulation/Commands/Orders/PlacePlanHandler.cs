using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handler of <see cref="PlacePlanCommand"/> (plan F9.6, D11): the placement rules again (the world may have changed
    /// since the preview), then <see cref="BuildingSpawner.PlacePlan"/> and <c>building.placed</c>; a plan the rules
    /// refuse raises <c>building.refused</c> with the reason. A player's placement also sends the selection to build it.
    /// </summary>
    public sealed class PlacePlanHandler : CommandHandler<PlacePlanCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.place-plan";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in PlacePlanCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Quarter < 0 || command.Building.Value >= context.World.Definitions.BuildingCount
                || (command.SelectionFlags & ~OrderFlags.Queue) != 0
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in PlacePlanCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            var query = new PlacementQuery(command.Building, tribe, command.Anchor, command.Quarter);
            PlacementResult result = world.Placement.Check(query);
            if (!result.Ok)
            {
                context.Events?.Emit(BuildingEvents.Refused(context.Tick, tribe, command.Building, query.Anchor, result.Reason));
                return;
            }

            if (BuildingSpawner.PlacePlan(world, command.Building, tribe, query.Anchor, command.Quarter, context.Tick, context.Events, out EntityId plan))
            {
                world.Tribes.SpendUse(tribe, command.Building);

                // The selection stays.
                if (command.SelectionBuilds && world.Selection.CountOf(tribe) > 0)
                {
                    BuildHandler.Issue(world, tribe, OrderSubject.Selection, default, plan,
                        command.SelectionFlags | OrderFlags.KeepSelection, context.Tick, context.Events);
                }
            }
        }
    }
}
