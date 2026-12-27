using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>dismantle</c> (ActivityKind 17, order <c>Dismantle</c>): a brave takes an own building in dismantle mode apart, a
    /// load at a time. The steps keep the original's sub-states, each entered on its first turn:
    /// <list type="bullet">
    /// <item>0 (<see cref="ActivityContext"/> entry): braves only (the order's person mask 0x4), the target an own building;
    /// else the order ends. Standing on one of its cells with nothing carried → 2, else → 1.</item>
    /// <item>1: routed walk to the door; within <c>doorReach</c> per axis the carried wood is dropped there, one pile per unit
    /// (sound 0xb each) → 2.</item>
    /// <item>2: straight walk toward the spawn point; within <c>spawnReach</c> → 5.</item>
    /// <item>5: every occupant is put out; work point = spawn point + work radius along a random heading (rand &amp; 0x7ff);
    /// straight walk there; within <c>pointReach</c> → 3.</item>
    /// <item>3: the builder's work animation (no sound) for <c>workTurns</c> + rand(<c>workRandom</c>) turns; then, while the
    /// repair delay is above 1, back to 2 (works again, takes nothing); else up to the unit's wood carry is taken out (the
    /// stage follows) → 1, or with no wood left the building is deleted at once (<see cref="BuildingDamage.Dismantled"/>) →
    /// 4.</item>
    /// <item>4: the building is gone, so the order ends (the original's walk to the door at 56 is never reached); the last
    /// load stays carried.</item>
    /// </list>
    /// Any number of braves work in parallel. A gone building or a cancelled order (dismantle mode turned off) ends it.
    /// </summary>
    public sealed class DismantleActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the door (sub-state 1).</summary>
        public const byte DoorStep = 1;

        /// <summary>Walking straight in toward the spawn point (sub-state 2).</summary>
        public const byte InStep = 2;

        /// <summary>Working; <see cref="UnitActivity.Timer"/> = turns left (sub-state 3).</summary>
        public const byte WorkStep = 3;

        /// <summary>The building was deleted (sub-state 4).</summary>
        public const byte DoneStep = 4;

        /// <summary>Walking to the work point (sub-state 5).</summary>
        public const byte PointStep = 5;

        /// <summary>The order cannot be carried out (not a brave, not an own building).</summary>
        public const byte FailedStep = 255;

        /// <summary>The sound of each pile dropped at the door (the original sound 0xb; played when F14 brings
        /// audio).</summary>
        public const int DropSound = 0xb;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Dismantle;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            OrderRecord record = world.Orders.Get(a.Order);
            EntityId building = record.Target;
            a.Other = building;
            a.Target = EntityId.None;
            a.Timer = 0;
            if (world.Definitions.Unit(unit.Definition).Role != UnitRole.Brave || (record.Flags & OrderFlags.Cancelled) != 0
                || !IsStanding(world, building) || world.Entities.Buildings.Get(building).Owner != unit.Owner)
            {
                a.Step = FailedStep;
                return;
            }

            a.Point = BuildingDismantle.OrderPoint(world, building);
            bool onIt = world.Footprints.TryGetBuilding(world.Map.Metrics.CellOf(unit.Transform.Position), out int slot) && slot == building.Index;
            ActivityMachine.NextStep(ref a, onIt && unit.CarriedWood == 0 ? InStep : DoorStep);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == FailedStep)
            {
                return ActivityResult.Failed;
            }

            if (!IsStanding(world, a.Other) || !world.Orders.IsLive(a.Order) || (world.Orders.Get(a.Order).Flags & OrderFlags.Cancelled) != 0)
            {
                return ActivityResult.Done;
            }

            DismantleRules rules = world.Definitions.Source.Economy.Dismantle;
            switch (a.Step)
            {
                case DoorStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        BuildingPoints.DoorPoints(world.Entities, a.Other, out WorldCoord door, out _);
                        a.Point = door;
                        MovementOrders.Begin(world, context.Id, door, context.Tick, exact: true);
                    }

                    if (Arrived(world, in unit, a.Point, rules.DoorReach))
                    {
                        Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
                        ActivityMachine.NextStep(ref a, InStep);
                    }

                    return ActivityResult.Continue;
                case InStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        a.Point = Spawn(world, a.Other);
                        MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick);
                    }

                    if (Arrived(world, in unit, a.Point, rules.SpawnReach))
                    {
                        ActivityMachine.NextStep(ref a, PointStep);
                    }

                    return ActivityResult.Continue;
                case PointStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        HutOccupancy.EjectAll(world, a.Other, context.Tick, context.Events);
                        a.Point = WorkPoint(world, a.Other);
                        MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick);
                    }

                    if (Arrived(world, in unit, a.Point, rules.PointReach))
                    {
                        ActivityMachine.NextStep(ref a, WorkStep);
                    }

                    return ActivityResult.Continue;
                case WorkStep:
                    return Work(in context, ref unit, rules);
                default:
                    return ActivityResult.Done;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (reason != ActivityExit.Destroyed)
            {
                WoodWork.StopWorking(in context, ref unit);
            }
        }

        private static ActivityResult Work(in ActivityContext context, ref UnitData unit, DismantleRules rules)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                IdleMoves.Stand(in context);
                UnitPoses.Set(ref unit, UnitPose.Working, context.Tick); // the builder's hammer (row 6), with no sound
                a.Timer = (ushort)Math.Min(ushort.MaxValue, rules.WorkTurns + world.Rng.NextRange(0, Math.Max(1, rules.WorkRandom)));
            }

            if (a.Timer > 1)
            {
                a.Timer--;
                return ActivityResult.Continue;
            }

            a.Timer = 0;
            WoodWork.StopWorking(in context, ref unit);
            ref BuildingData building = ref world.Entities.Buildings.Get(a.Other);
            if (building.RepairDelay > 1)
            {
                ActivityMachine.NextStep(ref a, InStep); // damaged lately: work again, take nothing
                return ActivityResult.Continue;
            }

            int carry = world.Definitions.Unit(unit.Definition).WoodCarry;
            if (unit.CarriedWood < carry)
            {
                int want = Math.Max(0, Math.Min(building.Wood, carry - unit.CarriedWood));
                int taken = want > 0 ? BuildingWood.Take(world, a.Other, want, 3, SimEventKinds.BuildingStage, context.Tick, context.Events, out _) : 0;
                building = ref world.Entities.Buildings.Get(a.Other);
                unit.CarriedWood += taken;
                if (taken > 0)
                {
                    context.Events.Emit(WoodEvents.Taken(context.Tick, context.Id, a.Other, taken));
                }

                if (building.Wood < 1)
                {
                    BuildingDamage.Dismantled(world, a.Other, context.Tick, context.Events);
                    ActivityMachine.NextStep(ref a, DoneStep);
                    return ActivityResult.Continue;
                }
            }

            ActivityMachine.NextStep(ref a, DoorStep); // carry it out
            return ActivityResult.Continue;
        }

        private static bool IsStanding(World world, EntityId building)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            return building.Kind == EntityKind.Building && buildings.IsAlive(building) && !buildings.IsDestroyRequested(building)
                && buildings.Get(building).Phase != BuildingPhase.Collapsing;
        }

        // Within reach of the point on each axis; a walk that stopped short counts as there (no route, pushed off).
        private static bool Arrived(World world, in UnitData unit, WorldCoord point, int reach) =>
            IdleMoves.WithinBox(world, unit.Transform.Position, point, reach) || !unit.Movement.IsMoving;

        private static WorldCoord Spawn(World world, EntityId building) =>
            BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(building));

        private static WorldCoord WorkPoint(World world, EntityId building)
        {
            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            int radius = Math.Max(0, world.Definitions.Building(data.Definition).Definition.WorkRadius);
            Angle direction = Angle.FromSteps(world.Rng.NextRange(0, Angle.StepsPerTurn));
            int x = (int)(((long)radius * direction.Sin().Raw) >> Fixed32.FractionBits);
            int z = (int)(((long)radius * direction.Cos().Raw) >> Fixed32.FractionBits);
            return world.Map.Metrics.Wrap(Spawn(world, building) + WorldOffset.FromUnits(x, z));
        }
    }
}
