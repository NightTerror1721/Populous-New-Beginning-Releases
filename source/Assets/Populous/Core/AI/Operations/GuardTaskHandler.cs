using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Guard"/> and <see cref="AiTaskKind.Patrol"/> (plan F15.7b, design module <c>defence</c>): the units
    /// the task holds man a defence post. A guard post guards <see cref="AiTask.TargetCell"/>; a patrol guards it and then,
    /// queued, the other end (the cell of <see cref="AiTask.TargetPoint"/>), so the walk between both ends is the patrol. Idle
    /// units get the orders again. A post's task hands each unit to the post once it is there (<see cref="PostArrival"/>)
    /// and ends with the last one; a worship guard keeps its units. Fails when every unit is lost; Defence ends it when the
    /// post goes away.
    /// </summary>
    public sealed class GuardTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _housed = new EntityId[OrderLimits.MaxListedUnits];
        private readonly AiTaskKind _kind;

        /// <summary>Idle again within this many ticks of an order counts as not reached (10 s).</summary>
        public const int QuickIdleTicks = 480;

        /// <summary>Quick idles in a row before the post counts as unreachable.</summary>
        public const int MaxQuickIdle = 3;

        /// <summary>A handler for <paramref name="kind"/> (<see cref="AiTaskKind.Guard"/> or <see cref="AiTaskKind.Patrol"/>).</summary>
        public GuardTaskHandler(AiTaskKind kind)
        {
            _kind = kind;
        }

        /// <inheritdoc />
        public AiTaskKind Kind => _kind;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Man(ref task, context, true);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context) => Man(ref task, context, false);

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        private AiTaskStatus Man(ref AiTask task, in AiContext context, bool first)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            if (!first)
            {
                count = PostArrival.Join(context, in task, _units, count);
                if (count == 0)
                {
                    return AiTaskStatus.Succeeded; // every unit is on its post: the post keeps them
                }
            }

            int idle = 0;
            int housed = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdleOrResting(context.Ai, context.View, _units[i]) && !TaskUnits.IsIdle(context.View, _units[i]))
                {
                    _housed[housed++] = _units[i]; // resting in a hut (a worship escort): out first, the guard order follows when idle
                }
                else if (first || TaskUnits.IsIdle(context.View, _units[i]))
                {
                    _idle[idle++] = _units[i];
                }
            }

            if (housed > 0)
            {
                context.Orders.Send(LeaveBuildingCommand.ForUnits(_housed, housed), task.Id);
            }

            if (idle == 0)
            {
                return AiTaskStatus.Running;
            }

            // Idle again soon after every order: the post cannot be reached or held (a patrol end in the sea re-ordered for
            // ever). Fail it; Defence waits before making it again.
            if (!first && context.Tick - task.LastOrderTick < context.Clock.Ticks(QuickIdleTicks))
            {
                task.QuickIdles++;
                if (task.QuickIdles >= MaxQuickIdle)
                {
                    task.FailReason = AiFailReason.Unreachable;
                    return AiTaskStatus.Failed;
                }
            }
            else
            {
                task.QuickIdles = 0;
            }

            task.LastOrderTick = (int)context.Tick;
            context.Orders.Send(GuardCommand.ForUnits(task.TargetCell, _idle, idle), task.Id);
            if (_kind == AiTaskKind.Patrol)
            {
                CellCoord end = context.View.Map.Metrics.CellOf(task.TargetPoint);
                context.Orders.Send(GuardCommand.ForUnits(end, _idle, idle, OrderFlags.Queue), task.Id);
            }

            return AiTaskStatus.Running;
        }
    }
}
