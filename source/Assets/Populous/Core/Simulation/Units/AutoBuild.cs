using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// An idle brave going to build by itself (<c>behaviour.autoBuild</c>): a plan or a building under construction of its
    /// tribe, not burning, with fewer builders than it takes, within <see cref="AutoBuildRules.RangeCells"/> whole cells and
    /// joined to the brave by land (the 1.5's check). The original takes the first of its list of plans; here the nearest, the
    /// lowest slot on a tie.
    /// </summary>
    public static class AutoBuild
    {
        /// <summary>Gives <paramref name="unit"/> a build order on the nearest site that takes it; false when there is none.</summary>
        internal static bool TryGo(in ActivityContext c, ref UnitData unit, AutoBuildRules rules)
        {
            World world = c.World;
            EntityId site = FindSite(world, unit.Owner, unit.Transform.Position, rules.RangeCells);
            if (site.IsNone)
            {
                return false;
            }

            BuildingPoints.DoorPoints(world.Entities, site, out WorldCoord door, out _);
            OrderHandle build = world.Orders.Create(OrderRecord.Create(OrderKind.Build, OrderFlags.None, unit.Owner, door, site, c.Tick));
            OrderIssue.IssueOne(world, c.Id, ref unit, build, OrderKind.Build, false, c.Tick, c.Events, out _);
            world.Orders.ReleaseIfUnreferenced(build);
            return true;
        }

        /// <summary>The nearest site of <paramref name="tribe"/> a brave at <paramref name="from"/> would go to; None when there is none.</summary>
        public static EntityId FindSite(World world, TribeId tribe, WorldCoord from, int rangeCells)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            MapMetrics metrics = world.Map.Metrics;
            int best = (rangeCells * rangeCells) + 1;
            EntityId found = EntityId.None;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.ReadAtSlot(slot);
                if (b.Owner != tribe || (b.Phase != BuildingPhase.Plan && b.Phase != BuildingPhase.Construction) || b.OnFire)
                {
                    continue;
                }

                int distance = metrics.HalfCellDistanceSquared(from, b.Transform.Position, wholeCells: true) / 4;
                EntityId id = buildings.IdAt(slot);
                if (distance >= best || buildings.IsDestroyRequested(id)
                    || world.Rosters.Count(slot, RosterKind.Builders) >= world.Definitions.Building(b.Definition).Definition.MaxBuilders)
                {
                    continue;
                }

                BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out _);
                if (WaysOnFoot.Joins(world, from, door))
                {
                    best = distance;
                    found = id;
                }
            }

            return found;
        }
    }
}
