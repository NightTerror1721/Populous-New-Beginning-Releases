using System;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.BringBack"/> and <see cref="AiTaskKind.FetchLost"/> (plan F15.5, design module <c>economy</c>) and
    /// <see cref="AiTaskKind.Retreat"/> and <see cref="AiTaskKind.FollowArmy"/> (plan F15.9a/c, design module <c>shaman</c>):
    /// the units the task holds walk to <see cref="AiTask.TargetPoint"/> (the base centre). A unit is let go once it is
    /// within <see cref="AiTask.ArriveCells"/> cells of it (the build radius; at least <see cref="ArriveCells"/>) or stops; the
    /// task succeeds when it holds nobody.
    /// </summary>
    public sealed class ReturnTaskHandler : IAiTaskHandler
    {
        /// <summary>Least distance to the destination that counts as back, in cells.</summary>
        public const int ArriveCells = 4;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <summary>A handler for <paramref name="kind"/> (BringBack, FetchLost, Retreat or FollowArmy).</summary>
        public ReturnTaskHandler(AiTaskKind kind)
        {
            if (kind != AiTaskKind.BringBack && kind != AiTaskKind.FetchLost && kind != AiTaskKind.Retreat && kind != AiTaskKind.FollowArmy)
            {
                throw new ArgumentException("BringBack, FetchLost, Retreat or FollowArmy only", nameof(kind));
            }

            Kind = kind;
        }

        /// <inheritdoc />
        public AiTaskKind Kind { get; }

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 240;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            if (TaskUnits.MoveAll(context, task, task.TargetPoint, _units) == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            MapMetrics metrics = context.View.Map.Metrics;
            int arrive = Math.Max(ArriveCells, task.ArriveCells) * MapMetrics.UnitsPerCell;
            int left = 0;
            int stranded = 0;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = _units[i];
                bool back = TaskUnits.TryPosition(context.View, unit, out WorldCoord at)
                    && metrics.IsWithinUnits(at, task.TargetPoint, arrive);
                if (!back && TaskUnits.IsStranded(context.View, unit))
                {
                    // It cannot walk there (another land mass): freed where it stands, not left to wear down for the task.
                    context.Claims.Release(unit);
                    TaskUnits.Unstick(context, unit, AiTaskId.None);
                    stranded++;
                }
                else if (back || TaskUnits.IsIdle(context.View, unit))
                {
                    context.Claims.Release(unit);
                }
                else
                {
                    left++;
                }
            }

            if (left == 0 && stranded > 0)
            {
                task.FailReason = AiFailReason.Unreachable;
                return AiTaskStatus.Failed;
            }

            return left == 0 ? AiTaskStatus.Succeeded : AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }
    }
}
