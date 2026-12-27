using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handler of <see cref="CancelPlanCommand"/> (plan F9.6): an own plan still in its plan phase is removed (<c>building.removed</c>).</summary>
    public sealed class CancelPlanHandler : CommandHandler<CancelPlanCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.cancel-plan";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in CancelPlanCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            EntityPool<BuildingData> buildings = context.World.Entities.Buildings;
            if (command.Plan.Kind != EntityKind.Building || !buildings.IsAlive(command.Plan))
            {
                return CommandRejectReason.WrongTarget;
            }

            ref BuildingData plan = ref buildings.Get(command.Plan);
            return plan.Owner == tribe && plan.Phase == BuildingPhase.Plan ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in CancelPlanCommand command, in CommandContext context) =>
            BuildingSpawner.Remove(context.World, command.Plan, context.Tick, context.Events);
    }
}
