using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Order <c>Board</c> (ActivityKind 38): walk to the vehicle's disembark point (a vessel) or to the vehicle itself (a
    /// flying one) and get on within <c>boardReach</c> per axis of it. A rider of another vehicle within
    /// <c>switchVehicleWithin</c> jumps toward the new one first (and walks on when he lands). The walk goal follows the
    /// vehicle. Done when on board; failed when the vehicle is gone, has drifted more than <c>boardOrderMaxDrift</c> from where
    /// it was when the order was given, is full, another tribe's, or the walk fails.
    /// </summary>
    public sealed class BoardActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the vehicle.</summary>
        public const byte WalkStep = 0;

        /// <summary>The order cannot be carried out.</summary>
        public const byte FailedStep = 255;

        // Re-aims the walk when the goal moved this far.
        private const int RetargetUnits = MapMetrics.UnitsPerCell / 2;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Board;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Other = world.Orders.Get(a.Order).Target;
            a.Step = WalkStep;
            a.SubTimer = 0;
            if (a.Other.Kind != EntityKind.Vehicle || !world.Entities.Vehicles.IsAlive(a.Other) || unit.Inside == a.Other)
            {
                a.Step = FailedStep;
                return;
            }

            if (unit.InVehicle)
            {
                // Riding another one: within reach it jumps toward the new one, else it cannot go.
                ref readonly VehicleData target = ref world.Entities.Vehicles.ReadAtSlot(a.Other.Index);
                if (!world.Map.Metrics.IsWithinUnits(unit.Transform.Position, target.Transform.Position,
                    world.Definitions.Source.VehicleRules.SwitchVehicleWithin))
                {
                    a.Step = FailedStep;
                    return;
                }

                world.Crew.Leave(world, context.Id, target.Transform.Position, false, context.Tick, context.Events);
                return; // the leave ended this activity: the order starts again when the unit lands
            }

            a.Point = Goal(world, a.Other);
            if (!MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true))
            {
                a.Step = FailedStep;
            }
        }

        // Walks stopped short of an unmoved boarding point before the order ends.
        private const int MaxStops = 3;

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == FailedStep || unit.InVehicle || unit.Movement.Status == MoveStatus.Failed
                || !world.Entities.Vehicles.IsAlive(a.Other) || world.Entities.Vehicles.IsDestroyRequested(a.Other))
            {
                return unit.Inside == a.Other ? ActivityResult.Done : ActivityResult.Failed;
            }

            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.ReadAtSlot(a.Other.Index);
            MapMetrics metrics = world.Map.Metrics;
            VehicleRules rules = world.Definitions.Source.VehicleRules;
            if (metrics.HalfCellDistanceSquared(vehicle.Transform.Position, world.Orders.Get(a.Order).Point, true) > rules.BoardOrderMaxDrift)
            {
                return ActivityResult.Failed;
            }

            WorldCoord goal = Goal(world, a.Other);
            if (InReach(world, unit.Transform.Position, goal, in vehicle))
            {
                return world.Crew.Board(world, a.Other, context.Id, context.Tick, context.Events) ? ActivityResult.Done : ActivityResult.Failed;
            }

            bool moved = !metrics.IsWithinUnits(goal, a.Point, RetargetUnits);
            if (moved || !unit.Movement.IsMoving)
            {
                // Stopped short of a boarding point that did not move (the boat lies off another shore): a few tries, then the
                // order ends instead of walking to the same closest point for ever (navigation stalls C5).
                a.SubTimer = moved ? (ushort)0 : (ushort)(a.SubTimer + 1);
                if (a.SubTimer > MaxStops)
                {
                    return ActivityResult.Failed;
                }

                a.Point = goal;
                if (!MovementOrders.Begin(world, context.Id, goal, context.Tick, exact: true))
                {
                    return ActivityResult.Failed;
                }
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        /// <summary>Where a boarder walks to: the disembark point of a vessel (or the vessel when it has none), a flying vehicle itself.</summary>
        public static WorldCoord Goal(World world, EntityId vehicle)
        {
            ref readonly VehicleData data = ref world.Entities.Vehicles.ReadAtSlot(vehicle.Index);
            if (!world.Definitions.Vehicle(data.Definition).Flies && DisembarkPoint.Find(world, in data, out WorldCoord point))
            {
                return point;
            }

            return data.Transform.Position;
        }

        // Within the vehicle's boarding reach of the goal, per axis (in the original: 311 for the boat).
        internal static bool InReach(World world, WorldCoord at, WorldCoord goal, in VehicleData vehicle)
        {
            int reach = world.Definitions.Vehicle(vehicle.Definition).Definition.BoardReach;
            WorldOffset away = world.Map.Metrics.Offset(at, goal);
            return Math.Abs(away.RawX >> WorldCoord.SubUnitBits) <= reach && Math.Abs(away.RawZ >> WorldCoord.SubUnitBits) <= reach;
        }
    }
}
