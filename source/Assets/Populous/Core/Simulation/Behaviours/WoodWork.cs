using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Resources;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// Steps shared by the two wood loops: walking to a source, chopping it (the carrier's <c>chopTurns</c>, a pile
    /// <c>pileChopTurns</c>) with the work pose, taking a load. No allocation.
    /// </summary>
    public static class WoodWork
    {
        /// <summary>Walks the unit to <paramref name="target"/> (an exact walk); false when it is gone.</summary>
        public static bool WalkTo(in ActivityContext c, EntityId target)
        {
            if (!IdleMoves.TryPosition(c.World, target, out WorldCoord at))
            {
                return false;
            }

            MovementOrders.Begin(c.World, c.Id, at, c.Tick, exact: true);
            return true;
        }

        /// <summary>True when the unit is within <c>reachUnits</c> (each axis) of <paramref name="target"/> or of its walk's goal (see the point overload).</summary>
        public static bool Reached(in ActivityContext c, in UnitData unit, EntityId target, WoodRules rules) =>
            IdleMoves.TryPosition(c.World, target, out WorldCoord at) && Reached(in c, in unit, at, rules);

        public static bool Reached(in ActivityContext c, in UnitData unit, WorldCoord point, WoodRules rules)
        {
            WorldCoord here = unit.Transform.Position;
            if (IdleMoves.WithinBox(c.World, here, point, rules.ReachUnits))
            {
                return true;
            }

            WorldCoord inland = ShoreLand.ShiftInland(c.World.Map, point);
            if (inland != point && IdleMoves.WithinBox(c.World, here, inland, rules.ReachUnits))
            {
                return true;
            }

            // The walk to it may have ended somewhere else again (the nearest walkable cell's centre): the goal it really has.
            if (!c.World.Movers.TryGet(c.Id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            // Not while it is still walking out of a building: its goal is then the door, not the point (a hut worker sent for
            // wood "chopped" the tree at the hut's door).
            ref MoverState m = ref pool.Mover(slot);
            return !m.ExitFirst && (m.RequestedGoal == point || m.RequestedGoal == inland) && IdleMoves.WithinBox(c.World, here, m.Goal, rules.ReachUnits);
        }

        /// <summary>Starts chopping <paramref name="source"/>: stops, faces it, work pose; the turns of a tree or a pile.</summary>
        public static ushort StartChop(in ActivityContext c, ref UnitData unit, EntityId source, WoodRules rules)
        {
            IdleMoves.Stand(in c);
            if (IdleMoves.TryPosition(c.World, source, out WorldCoord at))
            {
                IdleMoves.FaceTowards(in c, in unit, at, 1);
            }

            UnitPoses.Set(ref unit, UnitPose.Working, c.Tick);
            int turns = IsPile(c.World, source) ? rules.PileChopTurns : c.World.Definitions.Unit(unit.Definition).ChopTurns;
            Units.PersonSoundCues.Emit(c.World, c.World.Definitions.Content.PersonSounds.Chop, c.Id); // Sound 1
            return (ushort)System.Math.Max(1, turns);
        }

        /// <summary>
        /// One turn of a chop (<see cref="IdleMoves.CountDown"/>); true when it is over. From a pile the wood is lifted with
        /// sound 0xa on each turn still left (in the original: <c>--timer &gt; 0</c> on scenery model 11).
        /// </summary>
        public static bool ChopTurn(in ActivityContext c, EntityId source, ref ushort timer)
        {
            if (IdleMoves.CountDown(ref timer))
            {
                return true;
            }

            if (c.World.Events != null && c.World.Entities.Scenery.IsAlive(source) && IsPile(c.World, source))
            {
                Units.PersonSoundCues.Emit(c.World, c.World.Definitions.Content.PersonSounds.LiftWood, c.Id);
            }

            return false;
        }

        private static bool IsPile(World world, EntityId source) =>
            (world.Definitions.Scenery(world.Entities.Scenery.Get(source).Definition).Roles & SceneryRoles.Pile) != 0;

        /// <summary>The chop is over: the work pose ends and the unit takes what it can carry. Returns the units taken.</summary>
        public static int EndChop(in ActivityContext c, ref UnitData unit, EntityId source) => EndChop(in c, ref unit, source, false);

        /// <summary>The chop is over; with <paramref name="keepLast"/> a tree keeps its last unit. Returns the units taken.</summary>
        public static int EndChop(in ActivityContext c, ref UnitData unit, EntityId source, bool keepLast) => EndChop(in c, ref unit, source, keepLast ? 1 : 0);

        /// <summary>The chop is over; a tree keeps <paramref name="keep"/> units. Returns the units taken.</summary>
        public static int EndChop(in ActivityContext c, ref UnitData unit, EntityId source, int keep)
        {
            if (unit.Pose == UnitPose.Working)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
            }

            int carry = c.World.Definitions.Unit(unit.Definition).WoodCarry;
            return Wood.Take(c.World, source, c.Id, ref unit, carry, keep, c.Tick, c.Events);
        }

        /// <summary>Leaves the work pose (an interrupted chop).</summary>
        public static void StopWorking(in ActivityContext c, ref UnitData unit)
        {
            if (unit.Pose == UnitPose.Working)
            {
                UnitPoses.Set(ref unit, unit.Movement.IsMoving ? UnitPose.Walking : UnitPose.Standing, c.Tick);
            }
        }
    }
}
