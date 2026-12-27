using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Order <c>EnterBuilding</c> (ActivityKind 15): walk (routed) to an own building's door; within
    /// <c>economy.huts.enterReach</c> per axis drop any carried wood as piles there (kept when the hut stocks it for its
    /// upgrade), then walk in a straight line through the building toward its spawn point and go inside within that reach of
    /// it, keeping that position. While walking the unit counts against the building's room
    /// (<see cref="BuildingData.OccupantsIncoming"/>). At a training building one who comes within
    /// <c>economy.huts.queueJoinReach</c> of the door while the room is taken, or while others already wait, lines up in its
    /// door queue around the building (<see cref="DoorQueue"/>, the original substates 1–3) and goes in when it is the head and
    /// the room is free. Failed when the building is gone, not finished, not the unit's tribe's, full, or the walk fails.
    /// </summary>
    public sealed class EnterBuildingActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Walking to the door.</summary>
        public const byte WalkStep = 0;

        /// <summary>Walking straight in toward the spawn point.</summary>
        public const byte InStep = 1;

        /// <summary>In the building's door queue.</summary>
        public const byte QueueStep = 2;

        /// <summary>The order cannot be carried out.</summary>
        public const byte FailedStep = 255;


        // In the walk-in step the activity timer holds whether this unit is counted in the building's OccupantsIncoming; in the
        // queue step it counts down the turns before stepping up.
        private const int NotCounted = 0;
        private const int Counted = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.EnterBuilding;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Other = world.Orders.Get(a.Order).Target;
            a.Timer = NotCounted;
            // No room check yet: a full building is walked to all the same.
            if (!HutOccupancy.CanHold(world, a.Other, unit.Owner))
            {
                a.Step = FailedStep;
                return;
            }

            a.Step = WalkStep;
            BuildingPoints.DoorPoints(world.Entities, a.Other, out WorldCoord door, out _);
            a.Point = door;
            if (!MovementOrders.Begin(world, context.Id, door, context.Tick, exact: true))
            {
                a.Step = FailedStep;
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Step == FailedStep || !HutOccupancy.CanHold(world, a.Other, unit.Owner))
            {
                return ActivityResult.Failed;
            }

            if (a.Step == QueueStep)
            {
                return Queue(in context, ref unit);
            }

            if (unit.Movement.Status == MoveStatus.Failed)
            {
                return ActivityResult.Failed;
            }

            bool there = Near(world, unit.Transform.Position, a.Point);
            if (a.Step == WalkStep)
            {
                if (JoinsQueue(world, a.Other, in unit))
                {
                    a.Step = QueueStep;
                    a.SubTimer = NoSlot;
                    return Queue(in context, ref unit);
                }

                if (!there)
                {
                    return unit.Movement.IsMoving ? ActivityResult.Continue : ActivityResult.Failed; // stopped short of the door
                }

                if (unit.CarriedWood > 0)
                {
                    // Nobody goes in with wood: it stays at the door, where an upgrading hut counts it.
                    Wood.Drop(world, context.Id, ref unit, a.Point, context.Tick, context.Events);
                }

                // At the door (substate 4): no room, or as many walk-ins under way as the room → the order ends here, at the
                // door. Else the walk-in is reserved (counted as incoming) and starts.
                ref BuildingData target = ref world.Entities.Buildings.Get(a.Other);
                int room = world.Definitions.Building(target.Definition).Room;
                if (world.Rosters.Count(a.Other.Index, RosterKind.Occupants) >= room || target.OccupantsIncoming >= room)
                {
                    // A training building's waiters line up in its door queue; one of the type it makes, or one that can never
                    // train, is sent away.
                    if (DoorQueue.Queues(world, in target, in unit))
                    {
                        a.Step = QueueStep;
                        a.SubTimer = NoSlot;
                        return Queue(in context, ref unit);
                    }

                    return ActivityResult.Failed;
                }

                WalkIn(in context, ref unit);
                return ActivityResult.Continue;
            }

            if (world.Rosters.Count(a.Other.Index, RosterKind.Occupants) >= world.Definitions.Building(world.Entities.Buildings.Get(a.Other).Definition).Room)
            {
                return ActivityResult.Failed; // filled while walking in (substate 5): back out by the door (Exit)
            }

            if (!there && unit.Movement.IsMoving)
            {
                return ActivityResult.Continue;
            }

            Uncount(world, ref a);
            return HutOccupancy.Enter(world, context.Id, ref unit, a.Other, context.Tick, context.Events) ? ActivityResult.Done : ActivityResult.Failed;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            Uncount(context.World, ref unit.Activity);
            LeaveQueue(context.World, context.Id, in unit.Activity);

            // Stopped while walking in through the wall (the building upgraded, collapsed, changed hands, another order):
            // walk back out by the door instead of standing inside the model (a new order's walk replaces this one).
            if (reason != ActivityExit.Destroyed && unit.Activity.Step == InStep && unit.Inside.IsNone)
            {
                World world = context.World;
                EntityId building = unit.Activity.Other;
                if (building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(building))
                {
                    BuildingPoints.DoorPoints(world.Entities, building, out _, out WorldCoord drop);
                    MovementOrders.Begin(world, context.Id, drop, context.Tick);
                }
                else
                {
                    MovementOrders.Stop(world, context.Id, context.Tick);
                }
            }
        }

        /// <summary>
        /// Where people walk in to through the wall and vanish (and are born and come back out from): the shape's spawn point
        /// (hidden within <c>enterReach</c> of it, deep inside the model, so the walk from the door reads as going in by the
        /// door).
        /// </summary>
        public static WorldCoord WalkInPoint(World world, EntityId building) =>
            BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.ReadAtSlot(building.Index));

        // The activity's sub-timer holds the queue slot the unit is walking to or standing on (NoSlot: none yet).
        private const ushort NoSlot = ushort.MaxValue;

        // Substate 1 → 2: within queueJoinReach of the door per axis while others wait there or the room is taken (inside or
        // walking in), one who can train there lines up.
        private static bool JoinsQueue(World world, EntityId building, in UnitData unit)
        {
            ref BuildingData target = ref world.Entities.Buildings.Get(building);
            int reach = world.Definitions.Source.Economy.Huts.QueueJoinReach;
            WorldOffset away = world.Map.Metrics.Offset(unit.Transform.Position, unit.Activity.Point); // the door (walk goal)
            if (Math.Abs(away.RawX >> WorldCoord.SubUnitBits) >= reach || Math.Abs(away.RawZ >> WorldCoord.SubUnitBits) >= reach)
            {
                return false;
            }

            int room = world.Definitions.Building(target.Definition).Room;
            return (world.Rosters.Count(building.Index, RosterKind.Waiters) > 0
                    || world.Rosters.Count(building.Index, RosterKind.Occupants) >= room || target.OccupantsIncoming >= room)
                && DoorQueue.Queues(world, in target, in unit);
        }

        // Substate 3: in the queue. The head goes in when the room is free; the others walk to their slot (one step nearer each
        // time someone ahead leaves), stand there and face the one ahead (the head: the spawn point).
        private static ActivityResult Queue(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            ref BuildingData target = ref world.Entities.Buildings.Get(a.Other);
            if (!DoorQueue.Queues(world, in target, in unit))
            {
                return ActivityResult.Failed; // became the produced type, or one that cannot train
            }

            int index = world.Rosters.IndexOf(a.Other.Index, RosterKind.Waiters, context.Id);
            if (index < 0)
            {
                index = world.Rosters.Add(a.Other.Index, RosterKind.Waiters, context.Id);
                if (index < 0)
                {
                    index = world.Rosters.PerRun; // a longer queue than a run holds: the rest stand on the slot after the last
                }
            }

            int room = world.Definitions.Building(target.Definition).Room;
            HutRules rules = world.Definitions.Source.Economy.Huts;
            if (index == 0 && a.SubTimer == 0 && world.Rosters.Count(a.Other.Index, RosterKind.Occupants) < room && target.OccupantsIncoming < room
                && target.DoorBusyTurns == 0 && Near(world, unit.Transform.Position, DoorQueue.SlotPoint(world, a.Other, 0)))
            {
                // The head goes in (substate 3 → 6) when the door is free: out of the queue, the door busy, then the walk-in
                // as from the door.
                world.Rosters.Remove(a.Other.Index, RosterKind.Waiters, context.Id);
                target.DoorBusyTurns = (byte)Math.Min(byte.MaxValue, rules.DoorBusyQueueTurns);
                a.Timer = NotCounted;
                if (unit.CarriedWood > 0)
                {
                    Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
                }

                WalkIn(in context, ref unit);
                return ActivityResult.Continue;
            }

            if (a.SubTimer == NoSlot || a.SubTimer < index)
            {
                // Just joined (or pushed back): straight to its slot.
                MoveToSlot(in context, ref unit, index);
                return ActivityResult.Continue;
            }

            if (a.SubTimer > index)
            {
                // Someone ahead left: step up one after the other: wait until the one ahead stands on its new slot, then
                // queueMoveUpTurns more.
                if (a.Timer == 0)
                {
                    if (index == 0 || SlotOf(world, a.Other, index - 1) == index - 1)
                    {
                        a.Timer = (ushort)Math.Max(1, rules.QueueMoveUpTurns);
                    }
                }
                else if (--a.Timer == 0)
                {
                    MoveToSlot(in context, ref unit, index);
                    return ActivityResult.Continue;
                }
            }

            WorldOffset away = world.Map.Metrics.Offset(unit.Transform.Position, a.Point);
            bool atSlot = Math.Abs(away.RawX >> WorldCoord.SubUnitBits) < rules.QueueSlotReach
                && Math.Abs(away.RawZ >> WorldCoord.SubUnitBits) < rules.QueueSlotReach;
            if (atSlot)
            {
                if (unit.Movement.IsMoving)
                {
                    MovementOrders.Stop(world, context.Id, context.Tick);
                }

                // Face the one ahead (the head: the spawn point), also when the walk ended by itself between two turns.
                WorldCoord ahead = index == 0 ? WalkInPoint(world, a.Other) : DoorQueue.SlotPoint(world, a.Other, index - 1);
                WorldOffset toward = world.Map.Metrics.Offset(unit.Transform.Position, ahead);
                if ((toward.RawX != 0 || toward.RawZ != 0) && Core.Mathematics.Angle.Atan2(toward) != unit.Transform.Heading)
                {
                    IdleMoves.FaceTowards(in context, in unit, ahead, FaceTurns);
                }
            }
            else if (!atSlot && !unit.Movement.IsMoving)
            {
                // Stopped short (pushed, blocked, no route): try again later rather than drop the order (the original re-sends
                // the walk).
                if (context.TurnIndex % RetryTurns == 0)
                {
                    MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                }
            }

            return ActivityResult.Continue;
        }

        private static void MoveToSlot(in ActivityContext context, ref UnitData unit, int index)
        {
            ref UnitActivity a = ref unit.Activity;
            a.SubTimer = (ushort)Math.Min(index, NoSlot - 1);
            a.Timer = 0;
            a.Point = DoorQueue.SlotPoint(context.World, a.Other, index);
            MovementOrders.Begin(context.World, context.Id, a.Point, context.Tick, exact: true);
        }

        // The slot the waiter at queue index <paramref name="index"/> stands on or walks to (its own index when unknown).
        private static int SlotOf(World world, EntityId building, int index)
        {
            EntityId waiter = world.Rosters.Of(building.Index, RosterKind.Waiters)[index];
            if (!world.Entities.Units.IsAlive(waiter))
            {
                return index;
            }

            ref UnitActivity other = ref world.Entities.Units.Get(waiter).Activity;
            return other.Kind == ActivityKinds.EnterBuilding && other.Step == QueueStep && other.SubTimer != NoSlot ? other.SubTimer : index;
        }

        // Turns a waiter takes to face the one ahead, and between two tries to reach a slot it stopped short of.
        private const int FaceTurns = 4;
        private const int RetryTurns = 16;

        // Substate 4 → 5: counted as walking in, then straight through the wall toward the spawn point.
        private static void WalkIn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            world.Entities.Buildings.Get(a.Other).OccupantsIncoming++;
            a.Timer = Counted;
            a.Point = WalkInPoint(world, a.Other);
            a.Step = InStep;
            MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick);
        }

        private static void LeaveQueue(World world, EntityId id, in UnitActivity a)
        {
            if (a.Step == QueueStep && a.Other.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(a.Other))
            {
                world.Rosters.Remove(a.Other.Index, RosterKind.Waiters, id);
            }
        }

        private static bool Near(World world, WorldCoord position, WorldCoord point)
        {
            int reach = world.Definitions.Source.Economy.Huts.EnterReach;
            WorldOffset away = world.Map.Metrics.Offset(position, point);
            return System.Math.Abs(away.RawX >> WorldCoord.SubUnitBits) <= reach && System.Math.Abs(away.RawZ >> WorldCoord.SubUnitBits) <= reach;
        }

        private static void Uncount(World world, ref UnitActivity a)
        {
            if (a.Step != InStep || a.Timer == NotCounted)
            {
                return;
            }

            a.Timer = NotCounted;
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            if (a.Other.Kind == EntityKind.Building && buildings.IsAlive(a.Other))
            {
                ref BuildingData building = ref buildings.Get(a.Other);
                if (building.OccupantsIncoming > 0)
                {
                    building.OccupantsIncoming--;
                }
            }
        }
    }
}
