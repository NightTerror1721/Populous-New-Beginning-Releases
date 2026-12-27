using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.PopulateTower"/> (plan F15.7b, design module <c>defence</c>): the one unit the task holds goes into
    /// the own guard tower <see cref="AiTask.TargetEntity"/>; once inside it joins the tower's post (<see cref="PostArrival"/>)
    /// and the task ends. An
    /// idle unit still outside gets the order again. Fails when the tower is gone, no longer ours or not finished, full with
    /// someone else (TargetGone), not reached after <see cref="GuardTaskHandler.MaxQuickIdle"/> quick idles (Unreachable), or
    /// the unit is lost; Defence ends it when the tower post goes away.
    /// </summary>
    public sealed class PopulateTowerTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.PopulateTower;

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
            IWorldView view = context.View;
            bool tower = view.Entities.Buildings.TryRead(task.TargetEntity, out int towerSlot)
                && view.Entities.Buildings.Read(towerSlot).Owner == context.Tribe
                && view.Entities.Buildings.Read(towerSlot).Phase == BuildingPhase.Active;
            if (!tower)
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

            if (!first && PostArrival.Join(context, in task, _units, count) == 0)
            {
                return AiTaskStatus.Succeeded; // inside: the tower post keeps it
            }

            EntityId unit = _units[0];
            bool inside = view.Entities.Units.TryRead(unit, out int slot) && view.Entities.Units.Read(slot).Inside == task.TargetEntity;
            if (!inside && (first || TaskUnits.IsIdle(view, unit)))
            {
                if (!first && HutOccupancy.FreeRoom(view, task.TargetEntity) <= 0)
                {
                    // Someone else got in first (the shaman's station, a script…): the door refuses without a command
                    // rejection, so asking again would loop for ever (official-map runs 2026-12-11: 43k orders to one unit).
                    task.FailReason = AiFailReason.TargetGone;
                    return AiTaskStatus.Failed;
                }

                if (!first && context.Tick - task.LastOrderTick < context.Clock.Ticks(GuardTaskHandler.QuickIdleTicks))
                {
                    task.QuickIdles++;
                    if (task.QuickIdles >= GuardTaskHandler.MaxQuickIdle)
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
                context.Orders.Send(EnterBuildingCommand.ForUnits(task.TargetEntity, _units, 1), task.Id);
            }

            return AiTaskStatus.Running;
        }
    }
}
