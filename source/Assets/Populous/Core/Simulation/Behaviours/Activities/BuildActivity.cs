using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>build</c>: a builder of the plan or building <see cref="UnitActivity.Other"/>. It joins the roster (a full crew: it
    /// only walks there and the order ends); one who joins carrying wood first drops it at the door as piles. Then it carries
    /// out the task the coordinator gives it (<see cref="BuilderTasks"/>), one <see cref="BuilderStep"/> at a time: fetch wood
    /// (F8's loop, the steps below 16), work (under construction hammer at a random point within the work radius; on a plan
    /// wait 8–15 turns at a point at half of it), clear a body cell (chop a tree or take a pile and bring it in, remove
    /// anything else), level a point (F9.8), move own people off or step off in front of the door and face the site (ready). A
    /// new task restarts the step. When the building is finished the crew steps off and faces it, and the order ends when the
    /// roster is released; done at once when the building is gone.
    /// </summary>
    public sealed class BuildActivity : IUnitActivityHandler
    {
        private const byte WorkWalkStep = (byte)BuilderStep.WorkWalk;
        private const byte WorkStep = (byte)BuilderStep.Work;
        private const byte ClearWalkStep = (byte)BuilderStep.ClearWalk;
        private const byte ClearStep = (byte)BuilderStep.Clear;
        private const byte ClearCarryStep = (byte)BuilderStep.ClearCarry;
        private const byte LevelWalkStep = (byte)BuilderStep.LevelWalk;
        private const byte LevelStep = (byte)BuilderStep.Level;
        private const byte AroundWalkStep = (byte)BuilderStep.AroundWalk;
        private const byte ReadyStep = (byte)BuilderStep.Ready;
        private const int MaxOffPlanSteps = 32; // half cells: past any footprint
        private const byte FullCrewStep = (byte)BuilderStep.FullCrew;
        private const byte DropWalkStep = (byte)BuilderStep.DropWalk;

        private readonly FetchWoodActivity _fetch = new FetchWoodActivity();

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Build;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            EntityId building = world.Orders.Get(unit.Activity.Order).Target;
            ref UnitActivity a = ref unit.Activity;
            a.Other = building;
            a.Target = EntityId.None;
            if (!IsSite(world, building))
            {
                a.Step = FullCrewStep;
                return;
            }

            int maxBuilders = world.Definitions.Building(world.Entities.Buildings.Get(building).Definition).Definition.MaxBuilders;
            bool member = world.Rosters.IndexOf(building.Index, RosterKind.Builders, context.Id) >= 0;
            if ((!member && world.Rosters.Count(building.Index, RosterKind.Builders) >= maxBuilders)
                || world.Rosters.Add(building.Index, RosterKind.Builders, context.Id) < 0)
            {
                a.Step = FullCrewStep;
                BuildingPoints.DoorPoints(world.Entities, building, out WorldCoord door, out _);
                MovementOrders.Begin(world, context.Id, door, context.Tick);
                return;
            }

            BuilderTasks.Assign(world, building.Index, SiteSurvey.Run(world, building.Index));
            if (unit.CarriedWood > 0)
            {
                BeginDrop(in context, ref unit);
                return;
            }

            Begin(in context, ref unit, TaskOf(world, context.Id, building));
        }

        /// <summary>True when <paramref name="unit"/> is a builder stepped off and facing its site (the original's 9 / sub 6).</summary>
        public static bool IsReady(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Build && unit.Activity.Step == ReadyStep;

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == FullCrewStep)
            {
                return unit.Movement.IsMoving ? ActivityResult.Continue : ActivityResult.Done;
            }

            if (world.Rosters.IndexOf(a.Other.Index, RosterKind.Builders, context.Id) < 0 || (!IsSite(world, a.Other) && !IsClosing(world, a.Other)))
            {
                return ActivityResult.Done;
            }

            if (a.Step == DropWalkStep)
            {
                bool reached = WoodWork.Reached(in context, in unit, a.Point, world.Definitions.Source.Behaviour.Wood);
                if (reached || !unit.Movement.IsMoving)
                {
                    // One pile per load at the door (or where it stopped short); what cannot be dropped stays carried.
                    Wood.Drop(world, context.Id, ref unit, reached ? a.Point : unit.Transform.Position, context.Tick, context.Events);
                    Begin(in context, ref unit, TaskOf(world, context.Id, a.Other), dropFirst: false);
                }

                return ActivityResult.Continue;
            }

            BuilderTask task = TaskOf(world, context.Id, a.Other);
            if (task != Current(a.Step))
            {
                End(in context, ref unit);
                Begin(in context, ref unit, task);
                return ActivityResult.Continue;
            }

            switch (task)
            {
                case BuilderTask.FetchWood:
                    if (_fetch.Turn(in context, ref unit) != ActivityResult.Continue)
                    {
                        _fetch.Exit(in context, ref unit, ActivityExit.Finished);
                        BuilderTask rest = BuilderTasks.RestOf(in world.Entities.Buildings.Get(a.Other));
                        world.Rosters.SetTask(a.Other.Index, world.Rosters.IndexOf(a.Other.Index, RosterKind.Builders, context.Id), rest);
                        Begin(in context, ref unit, rest);
                    }

                    return ActivityResult.Continue;
                case BuilderTask.Work:
                    return Work(in context, ref unit);
                case BuilderTask.Clear:
                    return Clear(in context, ref unit);
                case BuilderTask.Level:
                    return Level(in context, ref unit);
                default:
                    if (a.Step == AroundWalkStep && !unit.Movement.IsMoving)
                    {
                        // Stepped off: face the site's centre at once, ready (no turn).
                        FaceCentre(in context, in unit, WorkCentre(world, a.Other));
                        a.Step = ReadyStep;
                    }
                    else if (a.Step == ReadyStep && !unit.Movement.IsMoving)
                    {
                        FaceCentre(in context, in unit, WorkCentre(world, a.Other)); // faces it again once shoved aside
                    }

                    return ActivityResult.Continue;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            ref UnitActivity a = ref unit.Activity;
            if (a.Step != FullCrewStep)
            {
                End(in context, ref unit);
                if (a.Other.Kind == EntityKind.Building)
                {
                    context.World.Rosters.Remove(a.Other.Index, RosterKind.Builders, context.Id);
                }
            }

            if (reason != ActivityExit.Destroyed)
            {
                WoodWork.StopWorking(in context, ref unit);
            }
        }

        private static bool IsSite(World world, EntityId building)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building) || world.Entities.Buildings.IsDestroyRequested(building))
            {
                return false;
            }

            return BuildingRepair.IsSite(world.Definitions, in world.Entities.Buildings.Get(building));
        }

        // A finished building whose crew is stepping off (BuildingMachine.Complete): the builders keep their Around step.
        private static bool IsClosing(World world, EntityId building) =>
            building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(building) && !world.Entities.Buildings.IsDestroyRequested(building)
            && world.Entities.Buildings.Get(building).CloseTurns > 0;

        private static BuilderTask TaskOf(World world, EntityId unit, EntityId building)
        {
            BuilderTask task = world.Rosters.TaskOf(building.Index, unit);
            return task == BuilderTask.None ? BuilderTask.Around : task;
        }

        // The task a step belongs to (steps below 16 are the fetch loop's).
        private static BuilderTask Current(byte step)
        {
            switch ((BuilderStep)step)
            {
                case BuilderStep.WorkWalk:
                case BuilderStep.Work:
                    return BuilderTask.Work;
                case BuilderStep.ClearWalk:
                case BuilderStep.Clear:
                case BuilderStep.ClearCarry:
                    return BuilderTask.Clear;
                case BuilderStep.LevelWalk:
                case BuilderStep.Level:
                    return BuilderTask.Level;
                case BuilderStep.AroundWalk:
                case BuilderStep.Ready:
                case BuilderStep.FullCrew:
                case BuilderStep.DropWalk:
                    return BuilderTask.Around;
                default:
                    return step < 16 ? BuilderTask.FetchWood : BuilderTask.Around;
            }
        }

        // Joined (or left a fetch) carrying wood: to the door first, where it is dropped as piles.
        private static void BeginDrop(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            BuildingPoints.DoorPoints(context.World.Entities, a.Other, out WorldCoord door, out _);
            a.Step = DropWalkStep;
            a.Point = door;
            MovementOrders.Begin(context.World, context.Id, door, context.Tick, exact: true);
        }

        private void Begin(in ActivityContext context, ref UnitData unit, BuilderTask task, bool dropFirst = true)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Timer = 0;
            a.SubTimer = 0;
            a.Target = EntityId.None;
            if (dropFirst && unit.CarriedWood > 0 && task != BuilderTask.FetchWood && task != BuilderTask.Clear)
            {
                BeginDrop(in context, ref unit);
                return;
            }

            switch (task)
            {
                case BuilderTask.FetchWood:
                    FetchWoodActivity.Start(in context, ref unit, a.Other);
                    return;
                case BuilderTask.Around:
                    StepOff(in context, ref unit);
                    return;
                case BuilderTask.MovePeople:
                    SiteMoveOff.Run(world, a.Other, context.Tick, context.Events); // then on with the rest until the next survey
                    break;
                case BuilderTask.Work:
                    a.Step = WorkWalkStep;
                    a.Point = WorkPoint(world, a.Other);
                    MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
                    return;
                case BuilderTask.Clear:
                    if (TryClearTarget(world, a.Other, out EntityId target))
                    {
                        a.Step = ClearWalkStep;
                        a.Target = target;
                        if (Wood.IsSource(world, target, WoodSourceKinds.Both))
                        {
                            Wood.Reserve(world, target);
                        }

                        WoodWork.WalkTo(in context, target);
                        return;
                    }

                    break;
                case BuilderTask.Level:
                    if (StartLevel(in context, ref unit))
                    {
                        return;
                    }

                    break;
            }

            // Nothing (more) to do for that task (nothing to clear or level, the people sent off): the rest until the next survey.
            BuilderTask rest = BuilderTasks.RestOf(in world.Entities.Buildings.Get(a.Other));
            int index = world.Rosters.IndexOf(a.Other.Index, RosterKind.Builders, context.Id);
            if (index >= 0)
            {
                world.Rosters.SetTask(a.Other.Index, index, rest);
            }

            Begin(in context, ref unit, rest, dropFirst);
        }

        // Step off, then face the site. A finished building's crew goes to the cell just in front of the door; a ready plan's
        // crew walks out all round it (below).
        private static void StepOff(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            World world = context.World;
            WorldCoord to = world.Entities.Buildings.Get(a.Other).Phase == BuildingPhase.Plan
                ? OffPlan(world, a.Other)
                : HutOccupancy.FrontCell(world, a.Other);
            a.Step = AroundWalkStep;
            a.Point = to;
            MovementOrders.Begin(world, context.Id, to, context.Tick);
        }

        // Heading from the centre (spawn point) to the door ± a random 0x200, walked until the cell under the builder has no
        // building body. Here: the first half-cell point along it on such a cell (its centre).
        private static WorldCoord OffPlan(World world, EntityId id)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord centre = WorkCentre(world, id);
            BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out _);
            WorldOffset outward = metrics.Offset(centre, door);
            Angle heading = (outward.RawX != 0 || outward.RawZ != 0 ? Angle.Atan2(outward) : Angle.FromSteps(0))
                + (world.Rng.NextRange(0, 0x400) - 0x200);
            int half = MapMetrics.UnitsPerCell / 2;
            for (int i = 1; i <= MaxOffPlanSteps; i++)
            {
                int x = (int)(((long)half * i * heading.Sin().Raw) >> Fixed32.FractionBits);
                int z = (int)(((long)half * i * heading.Cos().Raw) >> Fixed32.FractionBits);
                WorldCoord at = metrics.Wrap(centre + WorldOffset.FromUnits(x, z));
                if (!world.Footprints.TryGetBuilding(metrics.CellOf(at), out _))
                {
                    return metrics.CellCenter(metrics.CellOf(at));
                }
            }

            return HutOccupancy.FrontCell(world, id); // packed in by buildings all round: in front of the door
        }

        private static void FaceCentre(in ActivityContext context, in UnitData unit, WorldCoord centre)
        {
            WorldOffset d = context.World.Map.Metrics.Offset(unit.Transform.Position, centre);
            if ((d.RawX != 0 || d.RawZ != 0) && unit.Transform.Heading != Angle.Atan2(d))
            {
                MovementOrders.TurnNow(context.World, context.Id, Angle.Atan2(d), context.Tick);
            }
        }

        // Leaves the current step: releases what it held (a fetch's reservations and incoming wood, a clear's tree).
        private void End(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            BuilderTask current = Current(a.Step);
            if (current == BuilderTask.FetchWood)
            {
                _fetch.Exit(in context, ref unit, ActivityExit.Finished);
            }
            else if (current == BuilderTask.Clear && (a.Step == ClearWalkStep || a.Step == ClearStep) && !a.Target.IsNone)
            {
                Wood.Unreserve(context.World, a.Target);
            }

            WoodWork.StopWorking(in context, ref unit);
            a.Target = EntityId.None;
        }

        private static ActivityResult Work(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            SiteRules rules = world.Definitions.Source.Economy.Sites;
            if (a.Step == WorkWalkStep)
            {
                if (!unit.Movement.IsMoving)
                {
                    IdleMoves.Stand(in context);
                    a.Step = WorkStep;
                    if (world.Entities.Buildings.Get(a.Other).Phase == BuildingPhase.Plan)
                    {
                        // A plan: stand 8–15 turns, no hammer.
                        a.Timer = (ushort)world.Rng.NextRange(rules.WaitMinTurns, rules.WaitMaxTurns + 1);
                        return ActivityResult.Continue;
                    }

                    // Then hammer facing the site's centre for 16 + rand(16) turns (sub 4), and pick another spot.
                    WorldOffset toCentre = world.Map.Metrics.Offset(unit.Transform.Position, WorkCentre(world, a.Other));
                    if (toCentre.RawX != 0 || toCentre.RawZ != 0)
                    {
                        MovementOrders.Face(world, context.Id, Angle.Atan2(toCentre), 1);
                    }

                    UnitPoses.Set(ref unit, UnitPose.Working, context.Tick);
                    a.Timer = (ushort)world.Rng.NextRange(rules.WorkMinTurns, rules.WorkMaxTurns + 1);
                    EmitCue(in context, world.Definitions.Content?.BuildingCues.Hammer, unit.Transform.Position);
                }

                return ActivityResult.Continue;
            }

            if (IdleMoves.CountDown(ref a.Timer))
            {
                WoodWork.StopWorking(in context, ref unit);
                a.Step = WorkWalkStep;
                a.Point = WorkPoint(world, a.Other);
                MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick); // turn to it and walk straight there
            }

            return ActivityResult.Continue;
        }

        private ActivityResult Clear(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            WoodRules wood = world.Definitions.Source.Behaviour.Wood;
            switch (a.Step)
            {
                case ClearWalkStep:
                    if (!world.Entities.Scenery.IsAlive(a.Target) || world.Entities.Scenery.IsDestroyRequested(a.Target))
                    {
                        Begin(in context, ref unit, BuilderTask.Clear);
                        return ActivityResult.Continue;
                    }

                    if (WoodWork.Reached(in context, in unit, a.Target, wood) || !unit.Movement.IsMoving)
                    {
                        if (Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
                        {
                            a.Timer = WoodWork.StartChop(in context, ref unit, a.Target, wood);
                        }
                        else
                        {
                            IdleMoves.Stand(in context);
                            UnitPoses.Set(ref unit, UnitPose.Working, context.Tick);
                            a.Timer = (ushort)System.Math.Max(1, world.Definitions.Source.Economy.Sites.ClearTurns);
                        }

                        a.Step = ClearStep;
                    }

                    return ActivityResult.Continue;
                case ClearStep:
                    if (!IdleMoves.CountDown(ref a.Timer))
                    {
                        return ActivityResult.Continue;
                    }

                    if (!world.Entities.Scenery.IsAlive(a.Target) || world.Entities.Scenery.IsDestroyRequested(a.Target))
                    {
                        WoodWork.StopWorking(in context, ref unit);
                        Begin(in context, ref unit, BuilderTask.Clear);
                        return ActivityResult.Continue;
                    }

                    if (Wood.IsSource(world, a.Target, WoodSourceKinds.Both))
                    {
                        Wood.Unreserve(world, a.Target);
                        WoodWork.EndChop(in context, ref unit, a.Target);
                        a.Target = EntityId.None;
                        if (unit.CarriedWood > 0)
                        {
                            // Back to the entrance: what the plan cannot take lies there as piles, which count for it
                            // (WoodAtDoor), never on a body cell to be cleared again.
                            a.Step = ClearCarryStep;
                            BuildingPoints.DoorPoints(world.Entities, a.Other, out WorldCoord door, out _);
                            a.Point = door;
                            MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                            return ActivityResult.Continue;
                        }
                    }
                    else
                    {
                        WoodWork.StopWorking(in context, ref unit);
                        Wood.Remove(world, a.Target, SceneryRemoval.Destroyed, context.Tick, context.Events);
                    }

                    Begin(in context, ref unit, BuilderTask.Clear);
                    return ActivityResult.Continue;
                default:
                    // The load is dropped only at the entrance, all of it as piles; the fetchers take it in. Stopped short:
                    // walk on.
                    if (WoodWork.Reached(in context, in unit, a.Point, wood))
                    {
                        Wood.Drop(world, context.Id, ref unit, a.Point, context.Tick, context.Events);
                        Begin(in context, ref unit, BuilderTask.Clear);
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                    }

                    return ActivityResult.Continue;
            }
        }

        private static bool StartLevel(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!SiteLevelling.TryPick(world, a.Other.Index, out CellCoord point, out int target))
            {
                return false;
            }

            a.Step = LevelWalkStep;
            a.Point = WorldCoord.FromUnits(point.X * MapMetrics.UnitsPerCell, point.Z * MapMetrics.UnitsPerCell);
            a.SubTimer = (ushort)target;
            MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
            return true;
        }

        private ActivityResult Level(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            SiteRules rules = world.Definitions.Source.Economy.Sites;
            if (a.Step == LevelWalkStep)
            {
                if (IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, rules.FlattenReachUnits) || !unit.Movement.IsMoving)
                {
                    IdleMoves.Stand(in context);
                    UnitPoses.Set(ref unit, UnitPose.Levelling, context.Tick);
                    a.Step = LevelStep;
                    a.Timer = (ushort)System.Math.Max(1, rules.FlattenHitTurns);
                }

                return ActivityResult.Continue;
            }

            if (!IdleMoves.CountDown(ref a.Timer))
            {
                return ActivityResult.Continue;
            }

            MapMetrics metrics = world.Map.Metrics;
            CellCoord point = metrics.CellOf(a.Point);
            ref BuildingData building = ref world.Entities.Buildings.Get(a.Other);
            int step = world.Definitions.Building(building.Definition).Definition.FlattenStep;
            EmitCue(in context, world.Definitions.Content?.BuildingCues.Flatten, unit.Transform.Position); // each hop lands: sound 2
            if (!SiteLevelling.Step(world, point, a.SubTimer, step))
            {
                a.Timer = (ushort)System.Math.Max(1, rules.FlattenHitTurns);
                return ActivityResult.Continue;
            }

            WoodWork.StopWorking(in context, ref unit);
            if (!StartLevel(in context, ref unit))
            {
                Begin(in context, ref unit, BuilderTask.Around);
            }

            return ActivityResult.Continue;
        }

        private static void EmitCue(in ActivityContext context, int? cue, WorldCoord at)
        {
            if (cue.HasValue)
            {
                context.Events.Emit(EffectEvents.CueEvent(context.Tick, context.Id, cue.Value, 0, 0, at));
            }
        }

        private static WorldCoord WorkPoint(World world, EntityId id)
        {
            // A random point on a circle around the site's centre (the anchor cell's centre + the shape's spawn offset), radius
            // the definition's work radius, halved on a plan.
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            int radius = world.Definitions.Building(building.Definition).Definition.WorkRadius;
            if (building.Phase == BuildingPhase.Plan)
            {
                radius /= 2;
            }

            WorldCoord centre = BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in building);
            Angle direction = Angle.FromSteps(world.Rng.NextRange(0, Angle.StepsPerTurn));
            int x = (int)(((long)Math.Max(0, radius) * direction.Sin().Raw) >> Fixed32.FractionBits);
            int z = (int)(((long)Math.Max(0, radius) * direction.Cos().Raw) >> Fixed32.FractionBits);
            return world.Map.Metrics.Wrap(centre + WorldOffset.FromUnits(x, z));
        }

        // The site's centre the builders face while hammering (the same centre as their work circle).
        private static WorldCoord WorkCentre(World world, EntityId id) =>
            BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(id));

        // The first scenery on a body cell (footprint order) that no one else is chopping.
        private static bool TryClearTarget(World world, EntityId id, out EntityId target)
        {
            EntityRegistry entities = world.Entities;
            ref BuildingData building = ref entities.Buildings.Get(id);
            MapMetrics metrics = entities.Metrics;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            System.ReadOnlySpan<FootprintCell> cells =
                entities.Definitions.Building(building.Definition).Footprint.Cells(FootprintStats.QuarterOf(building.Transform.Heading));
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                int cell = metrics.CellIndex(new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z));
                for (int s = entities.SceneryIndex.First(cell); s >= 0; s = entities.SceneryIndex.Next(s))
                {
                    EntityId scenery = entities.Scenery.IdAt(s);
                    if (entities.Scenery.IsDestroyRequested(scenery))
                    {
                        continue;
                    }

                    if (!Wood.IsSource(world, scenery, WoodSourceKinds.Both) || Wood.IsFree(world, scenery))
                    {
                        target = scenery;
                        return true;
                    }
                }
            }

            target = EntityId.None;
            return false;
        }
    }
}
