using Populous.Core.Identity;
using Populous.Core.Randomness;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// The searches of the idle activities: food and water in rings of cells around a person (nearest ring first), and the
    /// stare check's random neighbour cell. Through the spatial index, no allocation.
    /// </summary>
    public static class IdleSearches
    {
        /// <summary>The first edible scenery in rings of cells around <paramref name="at"/> up to <paramref name="cells"/> out.</summary>
        public static bool FindFood(World world, WorldCoord at, int cells, out EntityId food)
        {
            MapMetrics map = world.Map.Metrics;
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            SpatialIndex index = world.Entities.SceneryIndex;
            CellCoord centre = map.CellOf(at);
            for (int r = 0; r <= cells; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                for (int i = 0; i < length; i++)
                {
                    int cell = map.CellIndex(RingCell(map, centre, r, i));
                    for (int slot = index.First(cell); slot >= 0; slot = index.Next(slot))
                    {
                        EntityId id = scenery.IdAt(slot);
                        if (scenery.IsDestroyRequested(id))
                        {
                            continue;
                        }

                        SceneryRoles roles = world.Definitions.Source.Scenery[scenery.AtSlot(slot).Definition.Value].Roles;
                        if ((roles & SceneryRoles.Edible) != 0)
                        {
                            food = id;
                            return true;
                        }
                    }
                }
            }

            food = EntityId.None;
            return false;
        }

        /// <summary>
        /// Where to drink at the first coast cell in rings of cells around <paramref name="at"/> up to
        /// <paramref name="cells"/> out: its centre when a person can stand there, else the centre of the nearest cell
        /// they can stand on (the coast cell itself is often the sloped edge of the sea).
        /// </summary>
        public static bool FindWater(World world, WorldCoord at, int cells, out WorldCoord drink)
        {
            MapMetrics map = world.Map.Metrics;
            NavLayer land = world.Navigation[0];
            NavMetrics nav = land.Grid.Metrics;
            CellCoord centre = map.CellOf(at);
            for (int r = 0; r <= cells; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                for (int i = 0; i < length; i++)
                {
                    CellCoord c = RingCell(map, centre, r, i);
                    if (ShoreShapes.ClassOf(world.Map.Cells[c].Shore) != TerrainClass.Coast)
                    {
                        continue;
                    }

                    drink = map.CellCenter(c);
                    if (!land.Grid.IsUsable(nav.Wrap((c.X * 2) + 1, (c.Z * 2) + 1)))
                    {
                        drink = Movement.Arrival.WalkableCellCentre(world, land, at, drink);
                    }

                    return true;
                }
            }

            drink = default;
            return false;
        }

        /// <summary>
        /// The stare check: a random cell of the 3 × 3 around <paramref name="at"/> (x drawn first, then z); a stare target
        /// there (stone head), a flying vehicle (balloon), or the first other person in it with a chance of
        /// <paramref name="personChance128"/> in 128. The person draw is made only when a person is found first.
        /// </summary>
        public static bool PickStareTarget(World world, EntityId self, WorldCoord at, SimRandom rng, int personChance128, out EntityId target)
        {
            MapMetrics map = world.Map.Metrics;
            CellCoord centre = map.CellOf(at);
            int dx = rng.NextInt(3) - 1;
            int dz = rng.NextInt(3) - 1;
            int cell = map.CellIndex(map.WrapCell(centre.X + dx, centre.Z + dz));
            EntityRegistry entities = world.Entities;

            for (int slot = entities.SceneryIndex.First(cell); slot >= 0; slot = entities.SceneryIndex.Next(slot))
            {
                SceneryRoles roles = world.Definitions.Source.Scenery[entities.Scenery.AtSlot(slot).Definition.Value].Roles;
                if ((roles & SceneryRoles.StareTarget) != 0 && !entities.Scenery.IsDestroyRequested(entities.Scenery.IdAt(slot)))
                {
                    target = entities.Scenery.IdAt(slot);
                    return true;
                }
            }

            for (int slot = entities.VehicleIndex.First(cell); slot >= 0; slot = entities.VehicleIndex.Next(slot))
            {
                if (world.Definitions.Vehicle(entities.Vehicles.AtSlot(slot).Definition).Movement.Domain == MovementDomain.Air
                    && !entities.Vehicles.IsDestroyRequested(entities.Vehicles.IdAt(slot)))
                {
                    target = entities.Vehicles.IdAt(slot);
                    return true;
                }
            }

            for (int slot = entities.UnitIndex.First(cell); slot >= 0; slot = entities.UnitIndex.Next(slot))
            {
                EntityId id = entities.Units.IdAt(slot);
                if (id == self || entities.Units.IsDestroyRequested(id))
                {
                    continue;
                }

                // Only the first other person counts: stare at them or at nothing (the original stops its walk there).
                if (rng.NextInt(128) < personChance128)
                {
                    target = id;
                    return true;
                }

                break;
            }

            target = EntityId.None;
            return false;
        }

        /// <summary>
        /// The heading toward the water from <paramref name="at"/>: its cell's shore direction on a coast cell, else toward
        /// the first neighbour cell that is not all land; <paramref name="keep"/> when there is none.
        /// </summary>
        public static Core.Mathematics.Angle WaterHeading(World world, WorldCoord at, Core.Mathematics.Angle keep)
        {
            MapMetrics map = world.Map.Metrics;
            CellCoord centre = map.CellOf(at);
            if (ShoreShapes.ClassOf(world.Map.Cells[centre].Shore) == TerrainClass.Coast)
            {
                return Movement.Arrival.ShoreDirection(world.Map, centre, keep);
            }

            for (int i = 0; i < 8; i++)
            {
                CellCoord c = RingCell(map, centre, 1, i);
                if (ShoreShapes.ClassOf(world.Map.Cells[c].Shore) != TerrainClass.Land)
                {
                    WorldOffset d = map.Offset(at, map.CellCenter(c));
                    return d.RawX == 0 && d.RawZ == 0 ? keep : Core.Mathematics.Angle.Atan2(d);
                }
            }

            return keep;
        }

        /// <summary>Cell <paramref name="i"/> of ring <paramref name="r"/> around <paramref name="centre"/> (wrapped).</summary>
        internal static CellCoord RingCell(MapMetrics map, CellCoord centre, int r, int i)
        {
            if (r == 0)
            {
                return centre;
            }

            int side = 2 * r;
            int t = i % side;
            int edge = i / side;
            CellCoord c = edge == 0 ? new CellCoord(centre.X - r + t, centre.Z - r)
                : edge == 1 ? new CellCoord(centre.X + r, centre.Z - r + t)
                : edge == 2 ? new CellCoord(centre.X + r - t, centre.Z + r)
                : new CellCoord(centre.X - r, centre.Z + r - t);
            return map.WrapCell(c.X, c.Z);
        }
    }
}
