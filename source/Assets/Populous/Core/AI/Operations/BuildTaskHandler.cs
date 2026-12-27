using System;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Build"/> (plan F15.6a, design module <c>construction</c>): places the plan of
    /// <see cref="AiTask.DefinitionId"/> at <see cref="AiTask.TargetCell"/> facing quarter <see cref="AiTask.Quarter"/>
    /// (phase <see cref="Placing"/>; the Construction manager gives it the plan when it appears), then keeps the builders the
    /// task holds on it (phase <see cref="Building"/>; they fetch the wood themselves) until it is finished. Fails when the
    /// rules refuse the plan, the plan is gone, every builder is lost, or nothing moves for <c>stuckTicks</c> while it is not
    /// waiting for wood (Timeout: the manager cancels it if still a bare plan, and avoids the spot).
    /// </summary>
    public sealed class BuildTaskHandler : IAiTaskHandler
    {
        /// <summary>Phase: the plan order is sent, waiting for the plan.</summary>
        public const byte Placing = 0;

        /// <summary>Phase: the plan exists (<see cref="AiTask.TargetEntity"/>).</summary>
        public const byte Building = 1;

        /// <summary>Phase: the rules refused the plan.</summary>
        public const byte RefusedPhase = 2;

        /// <summary>Ticks to wait for a sent plan to appear.</summary>
        public const int PlaceWaitTicks = 48;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Build;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            task.Timer = context.Tick;
            task.LastProgress = -1;
            if (task.Phase == Placing)
            {
                context.Orders.Send(new PlacePlanCommand(DefinitionIndex.FromInt(task.DefinitionId), task.TargetCell, task.Quarter), task.Id);
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            if (task.Phase == RefusedPhase || (task.Phase == Placing && context.Tick - task.Timer > context.Clock.Ticks(PlaceWaitTicks)))
            {
                task.FailReason = AiFailReason.Refused;
                return AiTaskStatus.Failed;
            }

            if (task.Phase == Placing)
            {
                return AiTaskStatus.Running;
            }

            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            if (!buildings.TryRead(task.TargetEntity, out int slot) || buildings.Read(slot).Owner != context.Tribe
                || buildings.Read(slot).Phase == BuildingPhase.Collapsing)
            {
                task.FailReason = AiFailReason.TargetGone;
                return AiTaskStatus.Failed;
            }

            ref readonly BuildingData building = ref buildings.Read(slot);
            if (!BuildingRepair.IsSite(context.View.Definitions, in building))
            {
                return AiTaskStatus.Succeeded;
            }

            int progress = Progress(in building, context.View);
            if (progress != task.LastProgress || WaitsForWood(context, in building))
            {
                task.LastProgress = progress;
                task.Timer = context.Tick;
            }
            else if (context.Tick - task.Timer > context.Parameters.Get(context.Ai.OperationsParameters.StuckTicks))
            {
                task.FailReason = AiFailReason.Timeout;
                return AiTaskStatus.Failed;
            }

            return SendIdle(ref task, context, _units, _idle) ? AiTaskStatus.Running : Lost(ref task);
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        /// <summary>Cells round a plan's anchor whose heights count as its progress while it is levelled.</summary>
        public const int LevelWindowCells = 3;

        // Stage, wood and flattening in one number: any change is progress. A plan is levelled before it starts (the terrain
        // changes, not the building): the heights round its anchor count too, so a long levelling on a hill is not taken for a
        // stuck site (level 23).
        internal static int Progress(in BuildingData building, IWorldView view)
        {
            int progress = unchecked((((((((int)building.Phase * 257) + building.Stage) * 65537) + building.Wood) * 31) + building.TargetHeight) * 31)
                + building.WoodIncoming;
            if (building.Phase != BuildingPhase.Plan)
            {
                return progress;
            }

            MapMetrics metrics = view.Map.Metrics;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            FootprintStats footprint = view.Definitions.Building(building.Definition).Footprint;
            int window = LevelWindowCells;
            if (footprint != null)
            {
                window = Math.Min(LevelWindowCells, footprint.RadiusCells(FootprintStats.QuarterOf(building.Transform.Heading))); // its own ground only: a neighbour's levelling is not its progress
            }

            for (int dz = -window; dz <= window; dz++)
            {
                for (int dx = -window; dx <= window; dx++)
                {
                    CellCoord cell = metrics.WrapCell(anchor.X + dx, anchor.Z + dz);
                    progress = unchecked((progress * 31) + view.Map.Heights[cell.X, cell.Z]);
                }
            }

            return progress;
        }

        // A site short of wood while the tribe has none in stock is waiting, not stuck.
        internal static bool WaitsForWood(in AiContext context, in BuildingData building) =>
            building.Phase != BuildingPhase.Plan && building.WoodIncoming == 0 && context.Ai.Wood.Stock == 0
            && building.Wood < context.View.Definitions.Building(building.Definition).Definition.WoodCost;

        // Sends the idle units the task holds (those resting in huts too) to build on its target; false when it holds nobody.
        internal static bool SendIdle(ref AiTask task, in AiContext context, EntityId[] units, EntityId[] idle)
        {
            int count = TaskUnits.Collect(context, task, units);
            if (count == 0)
            {
                return false;
            }

            int waiting = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdleOrResting(context.Ai, context.View, units[i]))
                {
                    idle[waiting++] = units[i];
                }
            }

            if (waiting > 0)
            {
                context.Orders.Send(BuildCommand.ForUnits(task.TargetEntity, idle, waiting), task.Id);
            }

            return true;
        }

        private static AiTaskStatus Lost(ref AiTask task)
        {
            task.FailReason = AiFailReason.Lost;
            return AiTaskStatus.Failed;
        }
    }
}
