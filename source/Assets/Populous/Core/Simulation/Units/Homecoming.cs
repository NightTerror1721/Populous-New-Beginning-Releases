using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// Converted people going home (<c>behaviour.homecoming</c>): a unit with <see cref="UnitData.GoesHome"/> that has waited
    /// <see cref="HomecomingRules.IdleTurns"/> turns with no order walks, once, to the door of its tribe's nearest finished
    /// guard tower, else to the centre of its reincarnation site, when that point is <see cref="HomecomingRules.FarCells"/>
    /// cells away or more; the mark is spent either way. Not the shaman (type 7) nor spies (type 5; the original walked its
    /// computer's spies home too: every tribe plays by its human's rules), nor a rider.
    /// </summary>
    public static class Homecoming
    {
        /// <summary>
        /// Sends <paramref name="unit"/>, marked and done waiting (<see cref="IdleTasks"/>), home; false when it does not go.
        /// </summary>
        internal static bool TryGo(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            UnitRole role = world.Definitions.Unit(unit.Definition).Role;
            if (role == UnitRole.Shaman || role == UnitRole.Spy)
            {
                return false;
            }

            unit.GoesHome = false; // spent before the search
            if (!TryFindHome(world, unit.Owner, unit.Transform.Position, out WorldCoord home))
            {
                return false;
            }

            int far = world.Definitions.Source.Behaviour.Homecoming.FarCells;
            if (world.Map.Metrics.HalfCellDistanceSquared(unit.Transform.Position, home, wholeCells: true) / 4 < far * far)
            {
                return false;
            }

            OrderHandle walk = world.Orders.Create(OrderRecord.Create(OrderKind.Move, OrderFlags.None, unit.Owner, home, EntityId.None, c.Tick));
            OrderIssue.IssueOne(world, c.Id, ref unit, walk, OrderKind.Move, false, c.Tick, c.Events, out _);
            world.Orders.ReleaseIfUnreferenced(walk);
            return true;
        }

        /// <summary>
        /// The door of <paramref name="tribe"/>'s finished guard tower nearest <paramref name="from"/> (whole-cell distance, the
        /// first one on a tie), else its site's centre; false when it has neither.
        /// </summary>
        public static bool TryFindHome(World world, TribeId tribe, WorldCoord from, out WorldCoord home)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            MapMetrics metrics = world.Map.Metrics;
            int best = int.MaxValue;
            int bestSlot = -1;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref BuildingData b = ref buildings.AtSlot(slot);
                if (b.Owner != tribe || b.Phase != BuildingPhase.Active || !world.Definitions.Building(b.Definition).Has(BuildingRoles.Garrison))
                {
                    continue;
                }

                int d = metrics.HalfCellDistanceSquared(from, b.Transform.Position, wholeCells: true);
                if (d < best)
                {
                    best = d;
                    bestSlot = slot;
                }
            }

            if (bestSlot >= 0)
            {
                BuildingPoints.DoorPoints(world.Entities, buildings.IdAt(bestSlot), out home, out _);
                return true;
            }

            return world.Sites.TryGetCentre(tribe, out home);
        }
    }
}
