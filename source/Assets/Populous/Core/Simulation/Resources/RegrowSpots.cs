using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Where a tree grows back: rings of cells 0 … n around the old cell, nearest first; a cell is good when it is land (shore
    /// class), has no scenery, nothing on it (<see cref="ICellOccupancy"/>) and its 4 half-cells are walkable on the land
    /// layer.
    /// </summary>
    public static class RegrowSpots
    {
        /// <summary>The nearest good cell within <paramref name="cells"/> of <paramref name="from"/>; false when none.</summary>
        public static bool Find(World world, CellCoord from, int cells, out CellCoord spot)
        {
            MapMetrics map = world.Map.Metrics;
            for (int r = 0; r <= cells; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                for (int i = 0; i < length; i++)
                {
                    CellCoord c = IdleSearches.RingCell(map, from, r, i);
                    if (IsGood(world, c))
                    {
                        spot = c;
                        return true;
                    }
                }
            }

            spot = default;
            return false;
        }

        /// <summary>True when a tree may grow on <paramref name="cell"/>.</summary>
        public static bool IsGood(World world, CellCoord cell)
        {
            MapMetrics map = world.Map.Metrics;
            if (ShoreShapes.ClassOf(world.Map.Cells[cell].Shore) != TerrainClass.Land
                || world.Entities.SceneryIndex.First(map.CellIndex(cell)) >= 0
                || world.CellOccupancy.IsOccupied(cell))
            {
                return false;
            }

            NavGrid grid = world.Navigation[0].Grid;
            NavMetrics nav = grid.Metrics;
            for (int dz = 0; dz < 2; dz++)
            {
                for (int dx = 0; dx < 2; dx++)
                {
                    if (!grid.IsUsable(nav.Wrap((cell.X * 2) + dx, (cell.Z * 2) + dz)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
