using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// A hut's next level: occupants raise the progress up to the definition's upgrade turns; full and the next level's
    /// starting wood stocked, the same entity becomes a site of the next level and its occupants come out to build it.
    /// </summary>
    public static class HutUpgrade
    {
        /// <summary>The next level of <paramref name="hut"/>, false when it has none.</summary>
        public static bool TryNext(World world, in BuildingData hut, out DefinitionIndex next)
        {
            string id = world.Definitions.Building(hut.Definition).Definition.UpgradeTo;
            next = default;
            return !string.IsNullOrEmpty(id) && world.Definitions.TryFindBuilding(id, out next);
        }

        /// <summary>
        /// True when the occupant <paramref name="unit"/> works for its hut (fetches the next level's wood, builds it): a
        /// brave. Deviation from the original (where only braves live in huts): here any unit may rest in one, and a warrior or
        /// preacher can neither carry wood nor build.
        /// </summary>
        public static bool WorksForHut(World world, in UnitData unit) =>
            world.Definitions.Unit(unit.Definition).Role == UnitRole.Brave;

        /// <summary>
        /// Wood units still missing for the next level (0 when stocked, or when there is no next level): its starting wood less
        /// the wood lying at the hut's door (braves drop their loads there, nobody carries wood inside).
        /// </summary>
        public static int WoodNeeded(World world, in BuildingData hut)
        {
            if (!TryNext(world, in hut, out DefinitionIndex next))
            {
                return 0;
            }

            return Math.Max(0, world.Definitions.Building(next).Definition.StartWoodUnits - WoodAtDoor(world, in hut, 0));
        }

        /// <summary>
        /// The wood of the piles on the door's cell of <paramref name="hut"/>; with <paramref name="take"/> &gt; 0, takes up to
        /// that many units from them (piles emptied are removed) and returns what it took.
        /// </summary>
        public static int WoodAtDoor(World world, in BuildingData hut, int take, long tick = 0, ISimEventWriter events = null)
        {
            WorldCoord door = BuildingPoints.Door(world.Definitions, world.Map.Metrics, in hut);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(door);
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            Spatial.SpatialIndex index = world.Entities.SceneryIndex;
            int found = 0;
            int next;
            for (int s = index.First(metrics.CellIndex(cell)); s != Spatial.SpatialIndex.None; s = next)
            {
                next = index.Next(s); // read first: removing a pile unlinks it
                if (!scenery.IsAliveSlot(s) || scenery.IsDestroyRequested(scenery.IdAt(s)))
                {
                    continue;
                }

                ref SceneryData item = ref scenery.AtSlot(s);
                if (item.Wood <= 0 || (world.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Pile) == 0)
                {
                    continue;
                }

                if (take <= 0)
                {
                    found += item.Wood;
                    continue;
                }

                int units = Math.Min(item.Wood, take - found);
                item.Wood -= units;
                found += units;
                if (item.Wood <= 0)
                {
                    Resources.Wood.Remove(world, scenery.IdAt(s), Resources.SceneryRemoval.Depleted, tick, events);
                }

                if (found >= take)
                {
                    break;
                }
            }

            return found;
        }



        /// <summary>
        /// Rebuilds <paramref name="id"/> as its next level (D14): same entity, next definition, construction with the
        /// stocked wood, progress and counters reset; every occupant comes out, the braves with a build order on it;
        /// <c>building.upgraded</c>. False when it has no next level.
        /// </summary>
        public static bool Upgrade(World world, EntityId id, long tick, ISimEventWriter events)
        {
            ref BuildingData hut = ref world.Entities.Buildings.Get(id);
            if (!TryNext(world, in hut, out DefinitionIndex next))
            {
                return false;
            }

            // The wood at the door becomes the new level's (the original's plan gets it through its builders).
            int stocked = WoodAtDoor(world, in hut, world.Definitions.Building(next).Definition.StartWoodUnits, tick, events);
            hut = ref world.Entities.Buildings.Get(id);
            CellCoord anchor = world.Map.Metrics.CellOf(hut.Transform.Position);
            bool restamp = world.Definitions.Building(next).Definition.Footprint != world.Definitions.Building(hut.Definition).Definition.Footprint;
            if (restamp)
            {
                // A mod's next level with another footprint: its cells replace the old ones.
                world.Footprints.Clear(id.Index, anchor, FootprintMap.CellsOf(world.Definitions, hut));
            }

            hut.Definition = next;
            if (restamp)
            {
                world.Footprints.Stamp(id.Index, hut.Owner, anchor, FootprintMap.CellsOf(world.Definitions, hut), true);
            }

            BuildingMachine.Reopen(ref hut);
            BuildingWood.Rebuilt(ref hut, stocked); // buildings.sites restages it from the wood (and completes it) on its next tick
            hut.WoodIncoming = 0;
            hut.UpgradeProgress = 0;
            hut.SprogCounter = 0;
            hut.IdleChecks = 0;
            hut.NoWood = false;
            hut.SiteNeeds = SiteNeeds.None;
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingUpgraded, id, hut));

            BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out _);
            OrderHandle build = world.Orders.Create(OrderRecord.Create(OrderKind.Build, OrderFlags.None, hut.Owner, door, id, tick));
            EntityPool<UnitData> units = world.Entities.Units;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(id.Index, RosterKind.Occupants);
                if (occupants.Length == 0)
                {
                    break;
                }

                EntityId unit = occupants[occupants.Length - 1];
                HutOccupancy.Leave(world, unit, tick, events);
                world.Rosters.Remove(id.Index, RosterKind.Occupants, unit);
                if (units.IsAlive(unit) && WorksForHut(world, in units.Get(unit)))
                {
                    // Braves build (as with a build order); the others only come out (any unit may rest in a hut).
                    OrderIssue.IssueOne(world, unit, ref units.Get(unit), build, OrderKind.Build, false, tick, events, out _);
                }
            }

            world.Orders.ReleaseIfUnreferenced(build);
            return true;
        }
    }
}
