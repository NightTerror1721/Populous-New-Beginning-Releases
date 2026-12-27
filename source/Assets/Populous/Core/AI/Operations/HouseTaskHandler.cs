using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.House"/> (plan F15.5, design module <c>economy</c>): the units the task holds go into the hut
    /// <see cref="AiTask.TargetEntity"/>. A unit is let go once it is inside (a housed unit belongs to nobody, so any manager
    /// may take it out) or stops outside; the task succeeds when it holds nobody and fails when the hut is gone, lost or no longer active.
    /// </summary>
    public sealed class HouseTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.House;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 120;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            if (HutOccupancy.FreeRoom(context.View, task.TargetEntity) <= 0)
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

            context.Orders.Send(EnterBuildingCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            bool hut = view.Entities.Buildings.TryRead(task.TargetEntity, out int hutSlot)
                && view.Entities.Buildings.Read(hutSlot).Owner == context.Tribe && view.Entities.Buildings.Read(hutSlot).Phase == BuildingPhase.Active;
            int count = TaskUnits.Collect(context, task, _units);
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = _units[i];
                bool inside = view.Entities.Units.TryRead(unit, out int slot) && view.Entities.Units.Read(slot).Inside == task.TargetEntity;
                if (inside || !hut || TaskUnits.IsIdle(view, unit))
                {
                    context.Claims.Release(unit);
                }
                else
                {
                    left++;
                }
            }

            if (!hut)
            {
                task.FailReason = AiFailReason.TargetGone;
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
