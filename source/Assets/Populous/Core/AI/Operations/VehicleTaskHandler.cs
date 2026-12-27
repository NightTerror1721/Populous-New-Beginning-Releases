using System;
using Populous.AI.Claims;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;
using Populous.Simulation.Vehicles;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Transport manager's tasks (plan F15.10a, design module <c>transport</c>). <see cref="AiTaskKind.BuildVehicle"/>: the
    /// braves the task holds work the vehicle hut <see cref="AiTask.TargetEntity"/> (the same order a player gives); a worker
    /// that becomes a made vehicle's driver, or dies, is let go; it runs until every worker is let go or the manager cancels
    /// it (fleet made), when the rest are stopped where they stand (a Move: hut work ends with any order). <see cref="AiTaskKind.FetchVehicle"/>: the driver the task
    /// holds steers vehicle <see cref="AiTask.TargetEntity"/> to <see cref="AiTask.TargetPoint"/>; done within
    /// <see cref="AiTask.ArriveCells"/> cells, Lost when the vehicle sinks or the driver leaves it.
    /// </summary>
    public sealed class VehicleTaskHandler : IAiTaskHandler
    {
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <summary>A handler for <paramref name="kind"/> (BuildVehicle or FetchVehicle).</summary>
        public VehicleTaskHandler(AiTaskKind kind)
        {
            if (kind != AiTaskKind.BuildVehicle && kind != AiTaskKind.FetchVehicle)
            {
                throw new ArgumentException("BuildVehicle or FetchVehicle only", nameof(kind));
            }

            Kind = kind;
            DefaultTimeoutTurns = 0;
            if (kind == AiTaskKind.FetchVehicle)
            {
                DefaultTimeoutTurns = 480;
            }
        }

        /// <summary>
        /// Turns a worker has to get to the hut (30 s). Later, one that neither works there nor fetches wood for it (a fight drew it
        /// off, and then a site or a hut took it in) is let go: it held the task, and so the hut without workers, for ever.
        /// </summary>
        public const int StrayTurns = 360;

        /// <inheritdoc />
        public AiTaskKind Kind { get; }

        /// <inheritdoc />
        public int DefaultTimeoutTurns { get; }

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            if (Kind == AiTaskKind.BuildVehicle)
            {
                context.Orders.Send(EnterBuildingCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            }
            else
            {
                context.Orders.Send(MoveCommand.ForUnits(task.TargetPoint, _units, count), task.Id);
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            return Kind == AiTaskKind.BuildVehicle ? AdvanceWork(ref task, context) : AdvanceFetch(ref task, context);
        }

        private AiTaskStatus AdvanceWork(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            bool hut = view.Entities.Buildings.TryRead(task.TargetEntity, out int hutSlot) && view.Entities.Buildings.Read(hutSlot).Owner == context.Tribe
                && view.Entities.Buildings.Read(hutSlot).Phase == BuildingPhase.Active;
            int count = TaskUnits.Collect(context, task, _units);
            int left = 0;
            bool late = context.Turn - task.StartedTurn > StrayTurns;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = _units[i];
                bool gone = !view.Entities.Units.TryRead(unit, out int slot) || !LifeMachine.CanTakeOrders(in view.Entities.Units.Read(slot))
                    || view.Entities.Units.Read(slot).InVehicle || (late && view.Entities.Units.Read(slot).Activity.Other != task.TargetEntity);
                if (gone || !hut)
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

        private AiTaskStatus AdvanceFetch(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            if (!view.Entities.Vehicles.TryRead(task.TargetEntity, out int slot) || (view.Entities.Vehicles.Read(slot).Flags & VehicleFlags.OutOfService) != 0
                || view.Entities.Vehicles.Read(slot).Health <= 0 || view.Crew.Driver(slot).IsNone)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            MapMetrics metrics = view.Map.Metrics;
            if (metrics.IsWithinUnits(view.Entities.Vehicles.Read(slot).Transform.Position, task.TargetPoint, Math.Max(1, task.ArriveCells) * MapMetrics.UnitsPerCell))
            {
                int count = TaskUnits.Collect(context, task, _units);
                for (int i = 0; i < count; i++)
                {
                    context.Claims.Release(_units[i]);
                }

                return AiTaskStatus.Succeeded;
            }

            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
            if (Kind != AiTaskKind.BuildVehicle)
            {
                return;
            }

            // The fleet is made: the workers still at the hut go back to their own business.
            int count = TaskUnits.Collect(context, task, _units);
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (context.View.Entities.Units.TryRead(_units[i], out int slot) && !context.View.Entities.Units.Read(slot).InVehicle)
                {
                    _units[kept++] = _units[i];
                }
            }

            // Hut workers stay on the map until an order takes them away (VehicleWork): a stop where the first one stands.
            if (kept > 0 && TaskUnits.TryPosition(context.View, _units[0], out WorldCoord at))
            {
                context.Orders.Send(MoveCommand.ForUnits(at, _units, kept), task.Id);
            }
        }
    }
}
