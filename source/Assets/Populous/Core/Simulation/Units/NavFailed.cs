using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// People ordered to a point they cannot reach on foot (the original <c>S_PERSON_NAVIGATION_FAILED</c> 33):
    /// <see cref="MovementOrders"/> leaves the mover <see cref="MoveStatus.Unreachable"/> instead of walking; while it is, the
    /// unit's activity does not run (its order waits, as the original's command list does while the person is out of
    /// UNDER_COMMAND), it shows <see cref="UnitPose.Lost"/> (arms up; the shaman's still STUCK frame) and
    /// <see cref="NavFailedRules"/> wears it down to death. A new order (its activity's movement starts again) or land that
    /// joins it to its goal (<see cref="LocomotionSystem"/> idle check) ends it.
    /// </summary>
    public static class NavFailed
    {
        /// <summary>
        /// True for the people it applies to: a tribe's own people (not wild people, creatures or the angel, whose roaming picks
        /// goals of its own).
        /// </summary>
        public static bool AppliesTo(World world, in UnitData unit)
        {
            if (unit.Owner.IsNeutral)
            {
                return false;
            }

            // Only a walk it was told to make (a player's or the AI's move order). A flee, a chase, a wander or a work trip keeps
            // going to the nearest point it can reach: standing lost there would freeze the activity that chose the point.
            if (unit.Activity.Kind != Behaviours.ActivityKinds.MoveOrder || unit.Activity.Step != Behaviours.Activities.MoveOrderActivity.WalkStep)
            {
                return false;
            }

            UnitRole role = world.Definitions.Unit(unit.Definition).Role;
            return role != UnitRole.Wild && role != UnitRole.Creature && role != UnitRole.AngelOfDeath;
        }

        /// <summary>
        /// It has just been left unable to walk to a new goal: the "can't go there" voice for its owner (0xe1, the shaman's 0xe2; the
        /// original plays it for the local player's order of the last 3 turns, ours for each new unreachable goal).
        /// </summary>
        internal static void Entered(World world, EntityId id, in UnitData unit, bool newGoal, long tick)
        {
            if (!newGoal)
            {
                return;
            }

            bool shaman = world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
            world.Events?.Emit(MovementEvents.Unreachable(tick, id, unit.Owner, shaman));
        }

        /// <summary>
        /// The unit's turn while it stands unable to reach its goal: its pose, and every
        /// <see cref="NavFailedRules.EveryTurns"/> turns its counter grows, or, once full, it loses
        /// <see cref="NavFailedRules.Damage"/> health (written straight, no shield, as the original; it dies at 0).
        /// </summary>
        public static void Turn(in ActivityContext c, ref UnitData unit)
        {
            if (unit.Pose != UnitPose.Lost)
            {
                UnitPoses.Set(ref unit, UnitPose.Lost, c.Tick);
            }

            NavFailedRules rules = c.World.Definitions.Source.Behaviour.NavFailed;
            if (c.TurnIndex % rules.EveryTurns != 0)
            {
                return;
            }

            // The original's limit is 0x20 for a tribe that gave up: those left where they cannot walk go fast.
            int limit = c.World.Tribes[unit.Owner].GaveUp ? System.Math.Min(GivenUpCounterLimit, rules.CounterLimit) : rules.CounterLimit;
            bool retry = (c.TurnIndex / rules.EveryTurns) % RetryEvery == 0;
            if (unit.NavFailedCounter < limit)
            {
                unit.NavFailedCounter = (short)System.Math.Min(short.MaxValue, unit.NavFailedCounter + rules.CounterStep);
                if (retry)
                {
                    Retry(in c, ref unit);
                }

                return;
            }

            if (retry && Retry(in c, ref unit))
            {
                return;
            }

            if (rules.Damage <= 0)
            {
                return;
            }

            c.World.Harm.Wound(c.Id, rules.Damage);
            if (unit.Health <= 0)
            {
                c.World.Harm.Kill(c.Id, new DamageSource(TribeId.Neutral, EntityId.None, -1, forced: true));
            }
        }

        // Counter steps between two tries of the walk (our lost state for a walk that gave up would otherwise wait for the land
        // to change).
        private const int RetryEvery = 4;

        private const int GivenUpCounterLimit = 32;

        /// <summary>
        /// The safety valve for any activity (no unit stays stuck for ever): a tribe person that keeps trying to get somewhere
        /// (an activity that walks, its point more than two cells away) without leaving its cell for
        /// <see cref="NavFailedRules.StallTurns"/> turns stands lost (<see cref="MoveStatus.Unreachable"/>): its activity
        /// stops, the counter runs and it dies unless an order frees it. One wading ashore that stays in the water as long
        /// drowns. True when it was just left lost.
        /// </summary>
        public static bool WatchStall(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            NavFailedRules rules = world.Definitions.Source.Behaviour.NavFailed;
            if (rules.StallTurns <= 0 || unit.Owner.IsNeutral)
            {
                return false;
            }

            MapMetrics metrics = world.Map.Metrics;
            int cell = metrics.CellIndex(metrics.CellOf(unit.Transform.Position)) + 1;
            ref MoverState m = ref unit.Movement;
            bool free = !unit.InBuilding && !unit.InVehicle && unit.Life == UnitLife.Alive;
            bool wading = free && m.Status == MoveStatus.MediumLost && unit.WadingAshore && unit.Activity.Kind != ActivityKinds.Drowning;
            bool trying = wading || (free && world.Activities.WatchesStall(in unit) && m.Status != MoveStatus.Waiting
                && !metrics.IsWithinUnits(unit.Transform.Position, m.RequestedGoal, StallReachCells * MapMetrics.UnitsPerCell));
            if (!trying || cell != unit.StallCell)
            {
                unit.StallCell = cell;
                unit.StallTurns = 0;
                return false;
            }

            if (++unit.StallTurns < rules.StallTurns)
            {
                return false;
            }

            unit.StallTurns = 0;
            if (wading)
            {
                // Wading ashore that never got there (a coast cell with no land strip under it): the sea takes it (Drowning).
                unit.WadingAshore = false;
                return false;
            }

            UnitRole role = world.Definitions.Unit(unit.Definition).Role;
            if (role == UnitRole.Wild || role == UnitRole.Creature || role == UnitRole.AngelOfDeath)
            {
                return false;
            }

            return MovementOrders.LoseAfterFailure(world, c.Id, c.Tick);
        }

        // Within this many cells (each axis) of its point it is there, not stuck on the way.
        private const int StallReachCells = 2;

        // Tries the walk of a move order again when the goal is on its land (a walk that got stuck, not an unreachable goal). The
        // counter goes on while it does not get out of its cell (Anchor). Other activities stuck for good stay lost.
        private static bool Retry(in ActivityContext c, ref UnitData unit)
        {
            if (unit.Activity.Kind != ActivityKinds.MoveOrder)
            {
                return false;
            }

            World world = c.World;
            if (!world.Movers.TryGet(c.Id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            NavLayer layer = world.Navigation[pool.Stats(slot).LayerIndex];
            if (MovementOrders.CannotWalkTo(world, pool, slot, layer, unit.Movement.RequestedGoal))
            {
                return false;
            }

            return MovementOrders.Begin(world, c.Id, unit.Movement.RequestedGoal, c.Tick, unit.Movement.Exact);
        }

        /// <summary>
        /// Starts or goes on with the counter as the unit stands lost at <paramref name="at"/>: it goes on while the unit is still in
        /// the cell where it started (a new order there does not save it), else it starts over from this cell.
        /// </summary>
        internal static void Anchor(World world, ref UnitData unit, Core.Spatial.WorldCoord at)
        {
            int cell = world.Map.Metrics.CellIndex(world.Map.Metrics.CellOf(at)) + 1;
            if (unit.NavFailedCell != cell)
            {
                unit.NavFailedCounter = 0;
                unit.NavFailedCell = cell;
            }
        }

        /// <summary>
        /// Ends it (its activity ended): the mover stands idle again. While it is still in the cell where the counter started the
        /// counter is kept (<see cref="Anchor"/>: lost there again, it goes on from where it was); out of it, it is cleared.
        /// </summary>
        public static void Clear(World world, EntityId id, ref UnitData unit, long tick)
        {
            if (unit.NavFailedCell != 0
                && unit.NavFailedCell != world.Map.Metrics.CellIndex(world.Map.Metrics.CellOf(unit.Transform.Position)) + 1)
            {
                unit.NavFailedCounter = 0;
                unit.NavFailedCell = 0;
            }

            if (unit.Movement.Status == MoveStatus.Unreachable)
            {
                MovementOrders.Stop(world, id, tick);
            }
        }
    }
}
