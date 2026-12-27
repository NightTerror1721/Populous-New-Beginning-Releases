using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Sabotage"/> (plan F15.8b, design module <c>military</c>): the spies the task holds disguise as
    /// the target's tribe (<see cref="AiTask.TargetTribe"/>) and attack the building <see cref="AiTask.TargetEntity"/>, which for
    /// spies is a sabotage. Succeeded when the building is gone or no longer the enemy's, or when every spy has been idle
    /// for <see cref="DoneIdleTicks"/> after the order (the deed is done); fails when every spy is lost.
    /// </summary>
    public sealed class SabotageTaskHandler : IAiTaskHandler
    {
        /// <summary>Idle time after which the spies count as done.</summary>
        public const int DoneIdleTicks = 96;

        private const byte Sent = 1;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Sabotage;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Advance(ref task, context);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            TribeId enemy = task.TargetTribe;
            if (!view.Entities.Buildings.TryRead(task.TargetEntity, out int slot) || view.Entities.Buildings.Read(slot).Owner != enemy
                || view.Relations.IsAllied(context.Tribe, enemy))
            {
                return AiTaskStatus.Succeeded;
            }

            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            if (task.Phase != Sent)
            {
                context.Orders.Send(DisguiseCommand.ForUnits(enemy, _units, count), task.Id);
                context.Orders.Send(AttackCommand.ForUnits(task.TargetEntity, view.Entities.Buildings.Read(slot).Transform.Position, 1, _units, count), task.Id);
                task.Phase = Sent;
                task.Timer = context.Tick;
                return AiTaskStatus.Running;
            }

            for (int i = 0; i < count; i++)
            {
                if (!TaskUnits.IsIdle(view, _units[i]))
                {
                    task.Timer = context.Tick;
                    return AiTaskStatus.Running;
                }
            }

            if (context.Tick - task.Timer >= context.Clock.Ticks(DoneIdleTicks))
            {
                return AiTaskStatus.Succeeded;
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }
    }
}
