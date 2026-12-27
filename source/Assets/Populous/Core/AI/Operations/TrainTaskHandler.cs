using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Train"/> (plan F15.6b, design module <c>training</c>): the braves the task holds go into the
    /// training building <see cref="AiTask.TargetEntity"/>; each one inside is let go (the building trains it). Done when
    /// nobody is left outside; fails when the building is gone or every brave stopped short.
    /// </summary>
    public sealed class TrainTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Train;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 300;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            if (!Usable(context, task.TargetEntity))
            {
                task.FailReason = AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            context.Orders.Send(EnterBuildingCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            if (!Usable(context, task.TargetEntity))
            {
                task.FailReason = AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            int count = TaskUnits.Collect(context, task, _units);
            int walking = 0;
            for (int i = 0; i < count; i++)
            {
                if (!context.View.Entities.Units.TryRead(_units[i], out int slot) || context.View.Entities.Units.Read(slot).Inside == task.TargetEntity)
                {
                    context.Claims.Release(_units[i]);
                }
                else if (TaskUnits.IsIdle(context.View, _units[i]))
                {
                    context.Claims.Release(_units[i]);
                }
                else
                {
                    walking++;
                }
            }

            return walking > 0 ? AiTaskStatus.Running : AiTaskStatus.Succeeded;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        private static bool Usable(in AiContext context, EntityId building) =>
            context.View.Entities.Buildings.TryRead(building, out int slot) && context.View.Entities.Buildings.Read(slot).Owner == context.Tribe
            && context.View.Entities.Buildings.Read(slot).Phase == BuildingPhase.Active;
    }
}
