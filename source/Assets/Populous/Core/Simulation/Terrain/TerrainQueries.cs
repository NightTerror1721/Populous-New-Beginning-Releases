using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Read-only questions about the ground that other systems ask (movement, building, spells, presentation). A thin
    /// view over the grid's cell layer: no state, no allocation.
    /// </summary>
    public readonly struct TerrainQueries
    {
        private readonly MapGrid _grid;

        /// <summary>Queries over <paramref name="grid"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
        public TerrainQueries(MapGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        /// <summary>Sea, coast or land (wrapped cell).</summary>
        public TerrainClass ClassOf(CellCoord cell) => ShoreShapes.ClassOf(_grid.Cells[cell].Shore);

        /// <summary>Shore shape of a cell (wrapped).</summary>
        public ShoreShape ShoreOf(CellCoord cell) => _grid.Cells[cell].Shore;

        /// <summary>0 (open sea) … 127.</summary>
        public int SlopeOf(CellCoord cell) => _grid.Cells[cell].Slope;

        /// <summary>True when units may not enter or build on the cell.</summary>
        public bool IsNoAccess(CellCoord cell) => (_grid.Cells[cell].Flags & CellTerrainFlags.NoAccess) != 0;

        /// <summary>The point the cell drains to: the first lowest of the nine points around the cell's point (wrapped).</summary>
        public CellCoord LowestNeighbourOf(CellCoord cell)
        {
            CellCoord offset = TerrainAnalysis.LowestNeighbourOffset(_grid.Cells[cell].LowestNeighbour);
            return _grid.Metrics.WrapCell(cell.X + offset.X, cell.Z + offset.Z);
        }
    }
}
