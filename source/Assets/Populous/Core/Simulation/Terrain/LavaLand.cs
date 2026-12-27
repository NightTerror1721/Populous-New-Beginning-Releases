using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Lava as the original keeps it: not a set of its own but the cell's code while the cell is destroyed land
    /// (<see cref="ScorchedLand"/>): lava from 0xc5, burning above 0x9f, cooled down to the scorch value 0x7f, then a queued
    /// scorch region fades it. Off destroyed land the byte is the cell's slope. The lava effects read and write it here and
    /// burn what stands on a hot point.
    /// </summary>
    internal static class LavaLand
    {
        private const int AirborneMargin = 48;

        /// <summary>
        /// The code of point (<paramref name="x"/>, <paramref name="z"/>): the destroyed-land value, else its slope byte (in
        /// the original: the highest minus the lowest of the point and its 8 neighbours, ÷ 8, 1 … 127; 0 when all of them are
        /// at sea level).
        /// </summary>
        public static int CodeAt(World world, int x, int z)
        {
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.WrapCell(x, z);
            if (world.ScorchedLand.IsDestroyedLand(cell))
            {
                return world.ScorchedLand.ValueAt(cell);
            }

            HeightLayer heights = world.Map.Heights;
            int max = 0;
            int min = HeightLayer.MaxHeight + 1;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int h = heights[cell.X + dx, cell.Z + dz];
                    max = Math.Max(max, h);
                    min = Math.Min(min, h);
                }
            }

            return max == 0 ? 0 : Math.Max(1, Math.Min(127, (max - min) >> 3));
        }

        /// <summary>
        /// The way lava runs from point (<paramref name="x"/>, <paramref name="z"/>): 0 when no neighbour is strictly lower
        /// than it, else 1 … 8 = (x, z + 1), (x + 1, z), (x, z − 1), (x − 1, z), (x + 1, z + 1), (x + 1, z − 1), (x − 1, z −
        /// 1), (x − 1, z + 1), the first lowest; <paramref name="nx"/>, <paramref name="nz"/> = that point.
        /// </summary>
        public static int DownhillOf(HeightLayer heights, int x, int z, out int nx, out int nz)
        {
            int best = 0;
            int lowest = heights[x, z];
            nx = x;
            nz = z;
            for (int i = 1; i <= 8; i++)
            {
                Neighbour(i, out int dx, out int dz);
                int h = heights[x + dx, z + dz];
                if (h < lowest)
                {
                    lowest = h;
                    best = i;
                }
            }

            if (best != 0)
            {
                Neighbour(best, out int dx, out int dz);
                nx = x + dx;
                nz = z + dz;
            }

            return best;
        }

        /// <summary>
        /// Burns what stands on point (<paramref name="x"/>, <paramref name="z"/>) for <paramref name="owner"/> (but the
        /// owner's own shaman; the buildings over the four cells round the point catch fire): the people on the ground there
        /// are set on fire for the owner (<see cref="BurningActivity"/>, dying <paramref name="death"/> if they burn out of
        /// life), the trees burn <paramref name="treeTurns"/> turns, the buildings burn (<see cref="Fire.Ignition"/>).
        /// <paramref name="scratch"/> is a list of the caller's to borrow.
        /// </summary>
        public static void Burn(World world, int x, int z, TribeId owner, int death, int treeTurns, List<EntityId> scratch)
        {
            EntityRegistry entities = world.Entities;
            MapMetrics metrics = world.Map.Metrics;
            int cell = metrics.CellIndex(new CellCoord(x, z));
            var ground = new TerrainSampler(world.Map);
            scratch.Clear();
            for (int slot = entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
            {
                ref UnitData unit = ref entities.Units.AtSlot(slot);
                if (!unit.Inside.IsNone || unit.Transform.Altitude > ground.HeightAt(unit.Transform.Position) + AirborneMargin)
                {
                    continue;
                }

                if (unit.Owner == owner && world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
                {
                    continue; // the owner's own shaman (model 7) is spared
                }

                scratch.Add(entities.Units.IdAt(slot));
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                BurningActivity.Begin(world, scratch[i], owner, death);
            }

            scratch.Clear();
            for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                if ((world.Definitions.Scenery(entities.Scenery.AtSlot(slot).Definition).Roles & SceneryRoles.Tree) != 0)
                {
                    scratch.Add(entities.Scenery.IdAt(slot));
                }
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                world.Ignition.Ignite(scratch[i], treeTurns, -1, owner);
            }

            scratch.Clear();
            for (int i = 0; i < 4; i++)
            {
                // The point's cell and the three others round it: (x, z), (x, z − 1), (x − 1, z − 1), (x − 1, z).
                var at = new CellCoord(x - (i >> 1), z - (((i + 1) >> 1) & 1));
                if (world.Footprints.TryGetBuilding(at, out int slot) && entities.Buildings.IsAliveSlot(slot))
                {
                    EntityId building = entities.Buildings.IdAt(slot);
                    bool seen = false;
                    for (int k = 0; k < scratch.Count; k++)
                    {
                        seen |= scratch[k] == building;
                    }

                    if (!seen)
                    {
                        scratch.Add(building);
                    }
                }
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                world.Ignition.Ignite(scratch[i], 0, -1, owner);
            }

            scratch.Clear();
        }

        private static void Neighbour(int index, out int dx, out int dz)
        {
            switch (index)
            {
                case 1: dx = 0; dz = 1; break;
                case 2: dx = 1; dz = 0; break;
                case 3: dx = 0; dz = -1; break;
                case 4: dx = -1; dz = 0; break;
                case 5: dx = 1; dz = 1; break;
                case 6: dx = 1; dz = -1; break;
                case 7: dx = -1; dz = -1; break;
                default: dx = -1; dz = 1; break;
            }
        }
    }
}
