using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Unhouse"/> (plan F15.5b, design module <c>economy</c>): the people the task holds come out of their
    /// huts (the player's leave order, listed). Each is let go once outside, so the manager that asked can take it.
    /// </summary>
    public sealed class UnhouseTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Unhouse;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 60;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            context.Orders.Send(LeaveBuildingCommand.ForUnits(_units, count), task.Id);
            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = _units[i];
                if (context.View.Entities.Units.TryRead(unit, out int slot) && context.View.Entities.Units.Read(slot).InBuilding)
                {
                    left++;
                }
                else
                {
                    context.Claims.Release(unit);
                }
            }

            return left == 0 ? AiTaskStatus.Succeeded : AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }
    }
}
