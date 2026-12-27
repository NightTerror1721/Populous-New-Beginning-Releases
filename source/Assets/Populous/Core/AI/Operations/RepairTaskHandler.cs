using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Repair"/> (plan F15.6a, design module <c>construction</c>): the braves the task holds build on the
    /// damaged building <see cref="AiTask.TargetEntity"/> (they bring the missing wood) until it is whole again. Fails when the
    /// building is gone, every builder is lost, or nothing moves for <c>stuckTicks</c> (not counted while it waits for wood or
    /// while the place is dangerous, when the builders hold off).
    /// </summary>
    public sealed class RepairTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Repair;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            task.Timer = context.Tick;
            task.LastProgress = -1;
            return Advance(ref task, context);
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            if (!buildings.TryRead(task.TargetEntity, out int slot) || buildings.Read(slot).Owner != context.Tribe
                || buildings.Read(slot).Phase == BuildingPhase.Collapsing)
            {
                task.FailReason = AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            ref readonly BuildingData building = ref buildings.Read(slot);
            if (!BuildingRepair.IsSite(context.View.Definitions, in building))
            {
                return AiTaskStatus.Succeeded;
            }

            // Builders hold off while the place is dangerous (they keep the task).
            if (EconomyModule.DangerPercent(context, building.Transform.Position) >= EconomyModule.HutDangerPercent)
            {
                task.Timer = context.Tick;
                return TaskUnits.Collect(context, task, _units) > 0 ? AiTaskStatus.Running : Lost(ref task);
            }

            int progress = BuildTaskHandler.Progress(in building, context.View);
            if (progress != task.LastProgress || BuildTaskHandler.WaitsForWood(context, in building))
            {
                task.LastProgress = progress;
                task.Timer = context.Tick;
            }
            else if (context.Tick - task.Timer > context.Parameters.Get(context.Ai.OperationsParameters.StuckTicks))
            {
                task.FailReason = AiFailReason.Timeout;
                return AiTaskStatus.Failed;
            }

            if (BuildTaskHandler.SendIdle(ref task, context, _units, _idle))
            {
                return AiTaskStatus.Running;
            }

            task.FailReason = AiFailReason.Lost;
            return AiTaskStatus.Failed;
        }

        private static AiTaskStatus Lost(ref AiTask task)
        {
            task.FailReason = AiFailReason.Lost;
            return AiTaskStatus.Failed;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }
    }
}
