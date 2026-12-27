using System;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.StockWood"/> and <see cref="AiTaskKind.CollectPiles"/> (plan F15.5b, design module <c>wood</c>):
    /// the gatherers the task holds make trips from the tree or pile <see cref="AiTask.TargetEntity"/> to
    /// <see cref="AiTask.TargetPoint"/> (the stock spot): gather one load, then (queued) walk there and drop it, the same
    /// orders a player would give. <see cref="AiTask.TripsOwed"/> = trips still owed; an idle gatherer gets the next one, or is
    /// let go when none is owed or the source is empty. Succeeds when every trip was made, fails when the source ran out.
    /// </summary>
    public sealed class WoodTripTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _one = new EntityId[1];

        /// <summary>A handler for <paramref name="kind"/> (StockWood or CollectPiles).</summary>
        public WoodTripTaskHandler(AiTaskKind kind)
        {
            if (kind != AiTaskKind.StockWood && kind != AiTaskKind.CollectPiles)
            {
                throw new ArgumentException("StockWood or CollectPiles only", nameof(kind));
            }

            Kind = kind;
        }

        /// <inheritdoc />
        public AiTaskKind Kind { get; }

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 900;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Step(ref task, context);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context) => Step(ref task, context);

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        /// <summary>Wood left on <paramref name="source"/> (0 when gone).</summary>
        public static int WoodOf(IWorldView view, EntityId source) =>
            view.Entities.Scenery.TryRead(source, out int slot) ? view.Entities.Scenery.Read(slot).Wood : 0;

        // A busy gatherer is kept (it gets its trip once idle); an idle one gets the next trip or is let go.
        private AiTaskStatus Step(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            bool source = WoodOf(view, task.TargetEntity) > 0;
            WoodBudget budget = context.Ai.Wood;
            if (Kind == AiTaskKind.StockWood && budget.Stock >= budget.High)
            {
                task.TripsOwed = 0; // the band is full: the trips under way end the batch
            }

            int count = TaskUnits.Collect(context, task, _units);
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = _units[i];
                if (!TaskUnits.IsIdle(view, unit) && view.Entities.Units.TryRead(unit, out _))
                {
                    left++;
                    continue;
                }

                if (task.TripsOwed > 0 && source && TaskUnits.IsIdle(view, unit))
                {
                    SendTrip(context, task, unit);
                    task.TripsOwed--;
                    left++;
                }
                else
                {
                    context.Claims.Release(unit);
                }
            }

            if (left > 0)
            {
                return AiTaskStatus.Running;
            }

            if (task.TripsOwed > 0)
            {
                task.FailReason = source ? AiFailReason.Lost : AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            return AiTaskStatus.Succeeded;
        }

        private void SendTrip(in AiContext context, in AiTask task, EntityId unit)
        {
            _one[0] = unit;
            // Trees keep their last unit (they regrow) while keepPerTree asks it, unless wood is Depleted (D14). The simulation
            // keeps exactly 1; a larger keepPerTree only steers which tree the trip is sent to (WoodModule's pick).
            GatherWoodCommand gather = GatherWoodCommand.ForUnits(task.TargetEntity, _one, 1);
            if (context.Parameters.Get(context.Ai.OperationsParameters.KeepPerTree) > 0 && context.Ai.Wood.Scarcity != WoodScarcity.Depleted)
            {
                gather.Flags = OrderFlags.KeepLastWood;
            }

            context.Orders.Send(gather, task.Id);
            MoveCommand move = MoveCommand.ForUnits(task.TargetPoint, _one, 1);
            move.Flags = OrderFlags.Queue;
            context.Orders.Send(move, task.Id);
            DropWoodCommand drop = DropWoodCommand.ForUnits(_one, 1);
            drop.Flags = OrderFlags.Queue;
            context.Orders.Send(drop, task.Id);
        }
    }
}
