using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Computes the derived data of every cell (<see cref="CellTerrain"/>) from the heights, with the original's rules, in
    /// three passes because each one reads what the previous one wrote around the cell:
    /// <list type="number">
    /// <item>Per cell, from the 3 × 3 points around its point: the diagonal, the lowest neighbour and the slope.</item>
    /// <item>Per cell, from the slopes of the four cells around its far corner: the shore shape.</item>
    /// <item>Per point at height 0 surrounded by land shapes: the sea-level pit fill (raised to 1).</item>
    /// </list>
    /// A filled pit never changes which cells are sea, so the fill never cascades; passes 1 and 2 run once more around
    /// filled points so slopes and diagonals see the new height (the original reaches the same state by running the
    /// whole update twice at load). <see cref="Rebuild"/> and <see cref="Refresh"/> give the same results. Integer
    /// only; no allocation after construction.
    /// </summary>
    public sealed class TerrainAnalysis
    {
        /// <summary>Cells a changed point can affect, on each side: slope ±1, shore +1 more, pit fill −1 more.</summary>
        public const int RefreshMargin = 2;

        /// <summary>
        /// Cells from a changed point within which a refresh reads (+1) or writes: the margin, the pit fill's re-run around a
        /// filled point (another margin) and one cell read beyond (plan F18.1 P8).
        /// </summary>
        public const int RefreshReach = (2 * RefreshMargin) + 1;

        private const int PointsAround = 9;

        // The nine points around a cell's point, in the original's order: itself, N, E, S, W, NE, SE, SW, NW. The index of the
        // first lowest one is LowestNeighbour.
        private static readonly int[] OffsetX = { 0, 0, 1, 0, -1, 1, 1, -1, -1 };
        private static readonly int[] OffsetZ = { 0, 1, 0, -1, 0, 1, -1, -1, 1 };

        private readonly MapGrid _grid;

        /// <summary>An analysis that writes into <paramref name="grid"/>'s cell layer (and fills pits in its heights).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
        public TerrainAnalysis(MapGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        /// <summary>Recomputes every cell (level load).</summary>
        public void Rebuild()
        {
            CellRegion whole = CellRegion.Whole(_grid.Metrics);
            ClassifyCells(whole);
            ShapeShores(whole);
            if (FillPits(whole, out _))
            {
                ClassifyCells(whole);
                ShapeShores(whole);
            }
        }

        /// <summary>
        /// Recomputes the cells whose data can depend on <paramref name="changedPoints"/> (e.g. from
        /// <see cref="HeightLayer.TryTakeChanges"/>) and returns the region of cells that may have changed (data or, by
        /// the pit fill, the height of their point), for whoever draws them.
        /// </summary>
        public CellRegion Refresh(CellRegion changedPoints)
        {
            MapMetrics metrics = _grid.Metrics;
            CellRegion cells = changedPoints.Expand(RefreshMargin, metrics);
            ClassifyCells(cells);
            ShapeShores(cells);
            if (FillPits(cells, out CellRegion filled))
            {
                CellRegion around = filled.Expand(RefreshMargin, metrics);
                ClassifyCells(around);
                ShapeShores(around);
                cells = cells.Union(around, metrics);
            }

            return cells;
        }

        /// <summary>
        /// The diagonal rule: true (split along (1,0)–(0,1)) when the corner furthest from the corners' mean
        /// (mean = sum / 4, rounded down) is <see cref="CellCorners.H00"/> or <see cref="CellCorners.H11"/>, ties with
        /// the other two included. A flat cell therefore uses the anti-diagonal.
        /// </summary>
        public static bool UsesAntiDiagonal(in CellCorners corners)
        {
            int mean = (corners.H00 + corners.H01 + corners.H10 + corners.H11) >> 2;
            int d00 = Math.Abs(mean - corners.H00);
            int d01 = Math.Abs(mean - corners.H01);
            int d10 = Math.Abs(mean - corners.H10);
            int d11 = Math.Abs(mean - corners.H11);
            int max = Math.Max(Math.Max(d00, d01), Math.Max(d10, d11));
            return max == d00 || max == d11;
        }

        /// <summary>The point a cell's <see cref="CellTerrain.LowestNeighbour"/> names, relative to the cell's point.</summary>
        /// <exception cref="ArgumentOutOfRangeException">An index outside 0 … 8.</exception>
        public static CellCoord LowestNeighbourOffset(int index)
        {
            if ((uint)index >= PointsAround)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "there are nine points around a cell");
            }

            return new CellCoord(OffsetX[index], OffsetZ[index]);
        }

        // Pass 1: diagonal, lowest neighbour and slope of each cell.
        private void ClassifyCells(CellRegion cells)
        {
            MapMetrics metrics = _grid.Metrics;
            HeightLayer heights = _grid.Heights;
            MapLayer<CellTerrain> layer = _grid.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                ref CellTerrain data = ref layer[cell];

                bool anti = UsesAntiDiagonal(CellCorners.Of(heights, cell.X, cell.Z));
                data.Flags = anti ? data.Flags | CellTerrainFlags.AntiDiagonal : data.Flags & ~CellTerrainFlags.AntiDiagonal;

                int min = int.MaxValue;
                int max = 0;
                int lowest = 0;
                for (int k = 0; k < PointsAround; k++)
                {
                    int h = heights[cell.X + OffsetX[k], cell.Z + OffsetZ[k]];
                    if (h < min)
                    {
                        min = h;
                        lowest = k;
                    }

                    if (h > max)
                    {
                        max = h;
                    }
                }

                data.LowestNeighbour = (byte)lowest;
                if ((data.Flags & CellTerrainFlags.Locked) == 0)
                {
                    data.Slope = (byte)(max == 0 ? 0 : Math.Clamp((max - min) >> 3, 1, 127));
                }

                if ((data.Flags & CellTerrainFlags.DestroyedLand) != 0 && data.Slope == 0)
                {
                    data.Slope = 1; // destroyed land keeps its code byte (≥ 0x5d), so it never reads as sea
                }
            }
        }

        // Pass 2: shore shape from the slopes of the cell and its N, NE and E neighbours.
        private void ShapeShores(CellRegion cells)
        {
            MapMetrics metrics = _grid.Metrics;
            MapLayer<CellTerrain> layer = _grid.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                int mask = (IntMath.Bit(layer[cell.X, cell.Z].Slope != 0) * (int)ShoreShape.LandHere)
                    | (IntMath.Bit(layer[cell.X, cell.Z + 1].Slope != 0) * (int)ShoreShape.LandNorth)
                    | (IntMath.Bit(layer[cell.X + 1, cell.Z + 1].Slope != 0) * (int)ShoreShape.LandNorthEast)
                    | (IntMath.Bit(layer[cell.X + 1, cell.Z].Slope != 0) * (int)ShoreShape.LandEast);
                layer[cell].Shore = (ShoreShape)mask;
            }
        }

        // Pass 3: a point at sea level whose four surrounding cells (the cell and its S, SW and W neighbours) all have
        // the land shape is raised to 1. Returns whether any point was raised, and the region of those points.
        private bool FillPits(CellRegion cells, out CellRegion filled)
        {
            MapMetrics metrics = _grid.Metrics;
            HeightLayer heights = _grid.Heights;
            MapLayer<CellTerrain> layer = _grid.Cells;
            bool any = false;
            filled = default;
            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                if (heights[cell.X, cell.Z] != 0
                    || layer[cell.X, cell.Z].Shore != ShoreShape.Land
                    || layer[cell.X, cell.Z - 1].Shore != ShoreShape.Land
                    || layer[cell.X - 1, cell.Z - 1].Shore != ShoreShape.Land
                    || layer[cell.X - 1, cell.Z].Shore != ShoreShape.Land)
                {
                    continue;
                }

                heights.SetDerived(cell.X, cell.Z, 1);
                CellRegion point = CellRegion.OfCell(cell, metrics);
                filled = any ? filled.Union(point, metrics) : point;
                any = true;
            }

            return any;
        }
    }
}
