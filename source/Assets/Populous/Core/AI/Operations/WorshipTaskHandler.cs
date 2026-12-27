using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Worship;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Worship"/> (plan F15.5, design module <c>economy</c>): the units the task holds worship at the site
    /// <see cref="AiTask.TargetEntity"/> until it gives its reward or closes (success). A unit that stops is let go; the task
    /// fails when nobody is left. Cancelled (danger), the worshippers walk back to <see cref="AiTask.TargetPoint"/>.
    /// </summary>
    public sealed class WorshipTaskHandler : IAiTaskHandler
    {
        /// <summary>Ticks after a worship order (<see cref="AiTask.Timer"/>: the last one sent) before an idle unit is let go.</summary>
        public const int OrderTicks = 2;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Worship;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            if (!WorshipSites.TryReadout(context.View, task.TargetEntity, context.Tribe, out _))
            {
                task.FailReason = AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            context.Orders.Send(WorshipCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            task.Timer = context.Tick;
            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            if (!WorshipSites.TryReadout(context.View, task.TargetEntity, context.Tribe, out _))
            {
                return AiTaskStatus.Succeeded; // the reward was given (to us or another tribe) or the site closed
            }

            int count = TaskUnits.Collect(context, task, _units);
            int left = 0;
            bool settled = context.Tick - task.Timer > context.Clock.Ticks(OrderTicks); // units sent just now have no order yet (applied next tick)
            for (int i = 0; i < count; i++)
            {
                if (settled && TaskUnits.IsIdle(context.View, _units[i]) && !WorshipsAt(context.View, _units[i], task.TargetEntity))
                {
                    context.Claims.Release(_units[i]);
                }
                else
                {
                    left++;
                }
            }

            if (left > 0)
            {
                return AiTaskStatus.Running;
            }

            task.FailReason = AiFailReason.Lost;
            return AiTaskStatus.Failed;
        }

        // A unit at the site (praying or resting) stays until the reward even with no order left. Before the top-up's braves
        // were let go the tick they were sent (no order yet) and kept worshipping unclaimed while more were sent, up to every
        // slot and out of the huts: huts stood empty and the tribe barely grew.
        private static bool WorshipsAt(IWorldView view, EntityId unit, EntityId site) =>
            view.Entities.Units.TryRead(unit, out int slot)
            && view.Entities.Units.Read(slot).Activity.Kind == Populous.Simulation.Behaviours.ActivityKinds.Worship
            && view.Entities.Units.Read(slot).Activity.Other == site;

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context) => TaskUnits.MoveAll(context, task, task.TargetPoint, _units);
    }
}
