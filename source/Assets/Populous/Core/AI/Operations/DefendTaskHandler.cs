using Populous.AI.Knowledge;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Defend"/> (plan F15.7a, design module <c>defence</c>): the defenders the task holds attack the area
    /// of <c>defendAreaCells</c> round the threat's centre (<see cref="AiTask.TargetPoint"/>, kept up to date by the Defence
    /// manager); idle ones get the order again, at most every <see cref="Squads.SquadRunner.ResendTicks"/> (1 s: a defender is not kept waiting long). Done, with everyone walking back to the base centre, when the threat is gone or
    /// out of reach (<see cref="DefenceModule.InReach"/>: off the territory and past pursueCells of it and of the base circle); fails
    /// when every defender is lost. A task in <see cref="DefenceModule.WarnPhase"/> (P3) holds its soldiers at the own building
    /// nearest to a warned group (<see cref="AiTask.TargetCell"/>) and turns into an ordinary defence when the group comes in.
    /// </summary>
    public sealed class DefendTaskHandler : IAiTaskHandler
    {
        /// <summary>A waiting soldier this close to the hold point stays where it is.</summary>
        private const int HoldCells = 3;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Defend;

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

            BaseLayout layout = context.Ai.Base;
            int index = DefenceModule.ThreatOf(context, task);
            bool gone = index < 0;
            if (!gone && task.Phase == DefenceModule.WarnPhase)
            {
                ref readonly Threat warned = ref context.Ai.Threats.At(index);
                if (warned.InTerritory)
                {
                    task.Phase = 0; // the group came in: fight it
                    task.ThreatKind = warned.Kind;
                    task.Timer = 0;
                }
                else if (!warned.Warned)
                {
                    gone = true; // it turned away
                }
                else
                {
                    Hold(ref task, context, count);
                    return AiTaskStatus.Running;
                }
            }

            if (gone || (task.Phase != DefenceModule.WarnPhase && !DefenceModule.InReach(context, layout, in context.Ai.Threats.At(index))))
            {
                count = TaskUnits.KeepWalkers(context, _units, count, layout.Centre);
                if (count > 0)
                {
                    context.Orders.Send(MoveCommand.ForUnits(layout.Centre, _units, count), task.Id);
                }

                return AiTaskStatus.Succeeded;
            }

            int idle = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdleOrResting(context.Ai, context.View, _units[i])) // Pick takes units resting in huts: the order brings them out
                {
                    _idle[idle++] = _units[i];
                }
            }

            // At most every SquadRunner.ResendTicks (1 s): an attack order with no enemy in reach ends at once, and asking every turn looped
            // (official-map runs 2026-12-11: thousands of identical orders to one defender).
            if (idle > 0 && (task.Timer == 0 || context.Tick - task.Timer >= context.Clock.Ticks(Squads.SquadRunner.ResendTicks)))
            {
                task.Timer = context.Tick;
                int radius = context.Parameters.Get(context.Ai.OperationsParameters.DefendAreaCells);
                context.Orders.Send(AttackCommand.ForUnits(EntityId.None, task.TargetPoint, radius, _idle, idle), task.Id);
            }

            return AiTaskStatus.Running;
        }

        // Waiting soldiers walk to the hold point (idle ones only, at most every ResendTicks) and stay there.
        private void Hold(ref AiTask task, in AiContext context, int count)
        {
            if (task.Timer != 0 && context.Tick - task.Timer < context.Clock.Ticks(Squads.SquadRunner.ResendTicks))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord hold = metrics.CellCenter(task.TargetCell);
            int idle = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdleOrResting(context.Ai, context.View, _units[i])
                    && !(context.View.Entities.Units.TryRead(_units[i], out int slot)
                        && metrics.IsWithinUnits(context.View.Entities.Units.Read(slot).Transform.Position, hold, HoldCells * MapMetrics.UnitsPerCell)))
                {
                    _idle[idle++] = _units[i];
                }
            }

            idle = TaskUnits.KeepWalkers(context, _idle, idle, hold);
            if (idle > 0)
            {
                task.Timer = context.Tick;
                context.Orders.Send(MoveCommand.ForUnits(hold, _idle, idle), task.Id);
            }
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context) => TaskUnits.MoveAll(context, task, context.Ai.Base.Centre, _units);
    }
}
