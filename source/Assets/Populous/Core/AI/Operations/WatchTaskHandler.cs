using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Watch"/> (plan F15.5c, design module <c>scouting</c>): the unit the task holds guards the watch post
    /// <see cref="AiTask.TargetCell"/> (the player's guard order) for as long as the task lives; a guard that stops is sent
    /// back. Fails when the unit dies; Scouting ends it when the post is no longer wanted.
    /// </summary>
    public sealed class WatchTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Watch;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Guard(ref task, context, true);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context) => Guard(ref task, context, false);

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        private AiTaskStatus Guard(ref AiTask task, in AiContext context, bool first)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            if (first || TaskUnits.IsIdle(context.View, _units[0]))
            {
                context.Orders.Send(GuardCommand.ForUnits(task.TargetCell, _units, count), task.Id);
            }

            return AiTaskStatus.Running;
        }
    }
}
