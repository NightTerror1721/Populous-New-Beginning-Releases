using Populous.AI.Knowledge;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Preach"/> (plan F15.8b, design module <c>military</c>): the preachers the task holds preach (their
    /// attack) round <see cref="AiTask.TargetPoint"/> within <c>engageRadius</c>; idle ones get the order again, at most every <see cref="SendAllToTaskHandler.ResendTicks"/>. Succeeded
    /// once, after the first order, no known person of the enemy (<see cref="AiTask.TargetTribe"/>) stands there and every
    /// preacher has been idle for a resend period; fails when
    /// every preacher is lost.
    /// </summary>
    public sealed class PreachTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Preach;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Advance(ref task, context);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            if (context.View.Relations.IsAllied(context.Tribe, task.TargetTribe))
            {
                return AiTaskStatus.Succeeded;
            }

            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            int idle = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdle(context.View, _units[i]))
                {
                    _idle[idle++] = _units[i];
                }
            }

            int radius = context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius);
            if (task.Phase == 1 && idle == count && context.Tick - task.Timer >= context.Clock.Ticks(SendAllToTaskHandler.ResendTicks)
                && !Listeners(context, task.TargetTribe, task.TargetPoint, radius))
            {
                return AiTaskStatus.Succeeded;
            }

            if (idle > 0 && (task.Phase != 1 || context.Tick - task.Timer >= context.Clock.Ticks(SendAllToTaskHandler.ResendTicks)))
            {
                task.Phase = 1;
                task.Timer = context.Tick;
                context.Orders.Send(AttackCommand.ForUnits(EntityId.None, task.TargetPoint, radius, _idle, idle), task.Id);
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        private static bool Listeners(in AiContext context, TribeId enemy, WorldCoord at, int radiusCells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                if (metrics.IsWithinUnits(known.Current.Position, at, radiusCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
