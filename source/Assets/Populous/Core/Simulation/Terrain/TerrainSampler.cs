using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Height of the ground anywhere, computed exactly like the original: each cell is two triangles split along the diagonal
    /// its <see cref="CellTerrainFlags.AntiDiagonal"/> flag chooses; the position inside the cell is taken with 8-bit precision
    /// (every 2 world units; the sub-unit part is ignored); each term of the interpolation is shifted on its own, rounding
    /// towards minus infinity. The terrain mesh uses the same triangles, so what is drawn is what the simulation samples.
    /// Stateless view over the grid; 0 B per call.
    /// </summary>
    public readonly struct TerrainSampler
    {
        private readonly MapGrid _grid;

        /// <summary>A sampler over <paramref name="grid"/> (its heights and diagonals).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
        public TerrainSampler(MapGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        /// <summary>The metrics of the sampled map (wrapping, offsets).</summary>
        public MapMetrics Metrics => _grid.Metrics;

        /// <summary>Height units (0 … 1,024) of the ground at <paramref name="position"/> (wrapped).</summary>
        public int HeightAt(WorldCoord position)
        {
            MapMetrics metrics = _grid.Metrics;
            int rawX = position.RawX & metrics.WorldRawMask;
            int rawZ = position.RawZ & metrics.WorldRawMask;
            int cellX = rawX >> MapMetrics.SubUnitsPerCellShift;
            int cellZ = rawZ >> MapMetrics.SubUnitsPerCellShift;

            // Fraction inside the cell in 256ths: whole world units (512 per cell) halved.
            int fx = (rawX >> (WorldCoord.SubUnitBits + 1)) & 255;
            int fz = (rawZ >> (WorldCoord.SubUnitBits + 1)) & 255;

            CellCorners c = CellCorners.Of(_grid.Heights, cellX, cellZ);
            return _grid.Cells[cellX, cellZ].IsAntiDiagonal
                ? AntiDiagonal(c, fx, fz)
                : MainDiagonal(c, fx, fz);
        }

        /// <summary>
        /// True when a building's body (<see cref="CellTerrainFlags.Structure"/>) or walk-blocking scenery
        /// (<see cref="CellTerrainFlags.Obstacle"/>: the worship sites) stands on the cell at <paramref name="position"/>:
        /// flyers cruise higher there.
        /// </summary>
        public bool IsStructureAt(WorldCoord position)
        {
            MapMetrics metrics = _grid.Metrics;
            int cellX = (position.RawX & metrics.WorldRawMask) >> MapMetrics.SubUnitsPerCellShift;
            int cellZ = (position.RawZ & metrics.WorldRawMask) >> MapMetrics.SubUnitsPerCellShift;
            return (_grid.Cells[cellX, cellZ].Flags & (CellTerrainFlags.Structure | CellTerrainFlags.Obstacle)) != 0;
        }

        /// <summary>
        /// The push (world units a half-step) the slope at <paramref name="position"/> adds to a body sliding on the ground:
        /// the downhill height difference of the triangle it is on along each axis × 3/8 (the same triangles as
        /// <see cref="HeightAt"/>), an axis zeroed when the points <see cref="SlopeProbeUnits"/> ahead and behind slope toward
        /// each other (a valley floor holds it).
        /// </summary>
        public void SlopeForce(WorldCoord position, out int forceX, out int forceZ)
        {
            Gradient(position, out forceX, out forceZ);
            int probe = SlopeProbeUnits << WorldCoord.SubUnitBits;
            Gradient(position + WorldOffset.FromRaw(probe, 0), out int aheadX, out _);
            Gradient(position + WorldOffset.FromRaw(-probe, 0), out int behindX, out _);
            Gradient(position + WorldOffset.FromRaw(0, probe), out _, out int aheadZ);
            Gradient(position + WorldOffset.FromRaw(0, -probe), out _, out int behindZ);
            if (aheadX < 0 && behindX > 0)
            {
                forceX = 0;
            }

            if (aheadZ < 0 && behindZ > 0)
            {
                forceZ = 0;
            }
        }

        /// <summary>Distance (world units) of the points <see cref="SlopeForce"/> compares to find a valley floor (0x4c).</summary>
        public const int SlopeProbeUnits = 0x4c;

        // the triangle's downhill differences (same triangle choice as HeightAt), × 3 >> 3 (towards minus infinity).
        private void Gradient(WorldCoord position, out int forceX, out int forceZ)
        {
            MapMetrics metrics = _grid.Metrics;
            int rawX = position.RawX & metrics.WorldRawMask;
            int rawZ = position.RawZ & metrics.WorldRawMask;
            int cellX = rawX >> MapMetrics.SubUnitsPerCellShift;
            int cellZ = rawZ >> MapMetrics.SubUnitsPerCellShift;
            int fx = (rawX >> (WorldCoord.SubUnitBits + 1)) & 255;
            int fz = (rawZ >> (WorldCoord.SubUnitBits + 1)) & 255;
            CellCorners c = CellCorners.Of(_grid.Heights, cellX, cellZ);
            int dx;
            int dz;
            if (_grid.Cells[cellX, cellZ].IsAntiDiagonal)
            {
                bool nearOrigin = fx + fz < 256;
                dx = nearOrigin ? c.H00 - c.H10 : c.H01 - c.H11;
                dz = nearOrigin ? c.H00 - c.H01 : c.H10 - c.H11;
            }
            else
            {
                bool belowDiagonal = fz < fx;
                dx = belowDiagonal ? c.H00 - c.H10 : c.H01 - c.H11;
                dz = belowDiagonal ? c.H10 - c.H11 : c.H00 - c.H01;
            }

            forceX = (dx * 3) >> 3;
            forceZ = (dz * 3) >> 3;
        }

        /// <summary>Height of the grid point (<paramref name="x"/>, <paramref name="z"/>), a cell corner (wrapped).</summary>
        public int HeightAtPoint(int x, int z) => _grid.Heights[x, z];

        /// <summary>The map it samples.</summary>
        public MapGrid Grid => _grid;

        // Split along (0,0)–(1,1): the triangle under the diagonal (fz < fx) holds corner 10, the other corner 01.
        private static int MainDiagonal(in CellCorners c, int fx, int fz)
        {
            if (fz < fx)
            {
                return c.H00 + (((c.H10 - c.H00) * fx) >> 8) + (((c.H11 - c.H10) * fz) >> 8);
            }

            return c.H00 + (((c.H11 - c.H01) * fx) >> 8) + (((c.H01 - c.H00) * fz) >> 8);
        }

        // Split along (1,0)–(0,1): the triangle near (0,0) uses corner 00 as its base, the other one corner 11.
        private static int AntiDiagonal(in CellCorners c, int fx, int fz)
        {
            if (fx + fz < 256)
            {
                return c.H00 + (((c.H10 - c.H00) * fx) >> 8) + (((c.H01 - c.H00) * fz) >> 8);
            }

            return c.H11 + (((c.H01 - c.H11) * (256 - fx)) >> 8) + (((c.H10 - c.H11) * (256 - fz)) >> 8);
        }
    }
}
