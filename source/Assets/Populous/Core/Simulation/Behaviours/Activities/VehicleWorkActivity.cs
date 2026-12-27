using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Work for a vehicle hut (ActivityKind 40): to a random spot within <c>hutWorkAround</c> of its work point (0x2f, 0x30),
    /// inside the hut's walls too, working there <c>hutWorkTurns</c> + rand <c>hutWorkRandomTurns</c> (0x31), then again.
    /// <see cref="UnitActivity.Other"/> = the hut; <see cref="UnitActivity.SubTimer"/> = turns worked (a lone worker goes for
    /// wood after <c>hutLoneFetchTurns</c>). Started and stopped by <see cref="VehicleWork"/>; done when the hut is gone,
    /// unfinished or another tribe's.
    /// </summary>
    public sealed class VehicleWorkActivity : IUnitActivityHandler
    {
        /// <summary>Starting: picks the first spot.</summary>
        public const byte OutStep = 0;

        /// <summary>Walking to a spot about the work point.</summary>
        public const byte ToSpotStep = 1;

        /// <summary>Working at the spot; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte WorkStep = 2;

        // Close enough to a spot to work there, and the turns a walk to it may take.
        private const int SpotReach = 128;
        private const int SpotWalkTurns = 32;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.VehicleWork;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Step = OutStep;
            unit.Activity.SubTimer = 0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            if (a.Other.Kind != EntityKind.Building || !buildings.IsAlive(a.Other) || buildings.IsDestroyRequested(a.Other))
            {
                return ActivityResult.Done;
            }

            ref readonly BuildingData hut = ref buildings.ReadAtSlot(a.Other.Index);
            if (hut.Phase != BuildingPhase.Active || hut.Owner != unit.Owner)
            {
                return ActivityResult.Done;
            }

            switch (a.Step)
            {
                case OutStep:
                    ToSpot(in context, ref unit, in hut);
                    return ActivityResult.Continue;
                case ToSpotStep:
                    if (unit.Movement.IsMoving && !IdleMoves.CountDown(ref a.Timer)
                        && !world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, SpotReach))
                    {
                        return ActivityResult.Continue; // a spot it cannot reach: works where it got to
                    }

                    MovementOrders.Stop(world, context.Id, context.Tick);

                    VehicleRules rules = world.Definitions.Source.VehicleRules;
                    a.Step = WorkStep;
                    a.Timer = (ushort)System.Math.Max(1, rules.HutWorkTurns + world.Rng.NextInt(System.Math.Max(1, rules.HutWorkRandomTurns)));
                    UnitPoses.Set(ref unit, UnitPose.Working, context.Tick);
                    return ActivityResult.Continue;
                default:
                    if (a.SubTimer < ushort.MaxValue)
                    {
                        a.SubTimer++;
                    }

                    if (IdleMoves.CountDown(ref a.Timer))
                    {
                        UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
                        ToSpot(in context, ref unit, in hut);
                    }

                    return ActivityResult.Continue;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Working)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // A random spot within hutWorkAround of the work point, also inside the hut: the original's workers hammer in the hut,
        // about the vehicle being built. A spot on another building: the work point.
        private static void ToSpot(in ActivityContext context, ref UnitData unit, in BuildingData hut)
        {
            World world = context.World;
            MapMetrics metrics = world.Map.Metrics;
            int around = world.Definitions.Source.VehicleRules.HutWorkAround;
            WorldCoord work = VehicleWork.ExitPoint(world, in hut);
            int distance = around > 0 ? world.Rng.NextInt(around + 1) : 0;
            WorldCoord spot = metrics.Wrap(work + DisembarkPoint.Ahead(world.Rng.NextInt(Angle.StepsPerTurn), distance));
            bool inHut = world.Footprints.TryGetBuilding(metrics.CellOf(spot), out int slot);
            if (inHut && slot != unit.Activity.Other.Index)
            {
                spot = work;
                inHut = world.Footprints.TryGetBuilding(metrics.CellOf(spot), out slot) && slot == unit.Activity.Other.Index;
            }

            unit.Activity.Step = ToSpotStep;
            unit.Activity.Point = spot;
            unit.Activity.Timer = SpotWalkTurns;
            bool fromHut = world.Footprints.TryGetBuilding(metrics.CellOf(unit.Transform.Position), out int at) && at == unit.Activity.Other.Index;
            if (inHut || fromHut)
            {
                MovementOrders.BeginStraight(world, context.Id, spot, context.Tick); // through the hut's walls
            }
            else
            {
                MovementOrders.Begin(world, context.Id, spot, context.Tick);
            }
        }
    }
}
