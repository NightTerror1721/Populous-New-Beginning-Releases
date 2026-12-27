using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.SendAllTo"/> (plan F15.8b, design module <c>military</c>): everyone the task holds goes to
    /// <see cref="AiTask.TargetPoint"/>, attacking round it within <c>engageRadius</c> when <see cref="AiTask.EngageAround"/>,
    /// else just walking there; idle ones get the order again, at most every <see cref="ResendTicks"/>. A walk is Succeeded
    /// once everyone stands idle within <see cref="ArrivedCells"/> (they are free again); an attack (the last stand) holds
    /// its people until it is cancelled; fails when everyone is lost.
    /// </summary>
    public sealed class SendAllToTaskHandler : IAiTaskHandler
    {
        /// <summary>Least time between two orders to the idle ones (2 s), so people standing at the place are not ordered every turn.</summary>
        public const int ResendTicks = 96;

        /// <summary>A walker this close to the place has arrived.</summary>
        public const int ArrivedCells = 3;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.SendAllTo;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Advance(ref task, context);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            int idle = 0;
            int arrived = 0;
            MapMetrics metrics = context.View.Map.Metrics;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdle(context.View, _units[i]))
                {
                    _idle[idle++] = _units[i];
                    if (TaskUnits.TryPosition(context.View, _units[i], out WorldCoord at)
                        && metrics.IsWithinUnits(at, task.TargetPoint, ArrivedCells * MapMetrics.UnitsPerCell))
                    {
                        arrived++;
                    }
                }
            }

            if (!task.EngageAround && arrived == count)
            {
                return AiTaskStatus.Succeeded; // everyone stands there: they are free again
            }

            if (idle == 0 || (task.Phase == 1 && context.Tick - task.Timer < context.Clock.Ticks(ResendTicks)))
            {
                return AiTaskStatus.Running;
            }

            task.Phase = 1;
            task.Timer = context.Tick;

            if (task.EngageAround)
            {
                int radius = context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius);
                context.Orders.Send(AttackCommand.ForUnits(EntityId.None, task.TargetPoint, radius, _idle, idle), task.Id);
            }
            else
            {
                context.Orders.Send(MoveCommand.ForUnits(task.TargetPoint, _idle, idle), task.Id);
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }
    }
}
