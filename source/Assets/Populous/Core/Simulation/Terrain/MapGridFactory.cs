using System;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Simulation.Terrain
{
    /// <summary>Builds the logical map of a level: heights, no-access cells, then the derived cell data (<see cref="TerrainAnalysis"/>).</summary>
    public static class MapGridFactory
    {
        /// <summary>A new grid for <paramref name="level"/>. Allocates the layers; call once per match.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="level"/> is null.</exception>
        public static MapGrid Create(LevelDefinition level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            var grid = new MapGrid(new MapMetrics(level.Size));
            grid.Heights.Load(level.Heights.Values);
            for (int i = 0; i < level.NoAccessCells.Count; i++)
            {
                grid.Cells[level.NoAccessCells[i]].Flags |= CellTerrainFlags.NoAccess;
            }

            new TerrainAnalysis(grid).Rebuild();
            return grid;
        }
    }
}
