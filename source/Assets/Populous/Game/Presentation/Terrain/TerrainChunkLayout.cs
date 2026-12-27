using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// How the terrain is cut into meshes: square chunks of 16 × 16 cells, numbered row by row (index = x + z × side).
    /// A 64 map has 4 × 4 chunks, 128 has 8 × 8 and 256 has 16 × 16. Small enough to rebuild one in well under a
    /// millisecond when the land changes, big enough to keep the draw calls few.
    /// </summary>
    public readonly struct TerrainChunkLayout
    {
        /// <summary>Cells per chunk side.</summary>
        public const int CellsPerChunk = 16;

        /// <summary>log2 of <see cref="CellsPerChunk"/>.</summary>
        public const int CellsPerChunkShift = 4;

        private readonly MapMetrics _metrics;

        /// <summary>The layout of a map of <paramref name="metrics"/>.</summary>
        /// <exception cref="ArgumentException">Default metrics.</exception>
        public TerrainChunkLayout(MapMetrics metrics)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("the map metrics are not set", nameof(metrics));
            }

            _metrics = metrics;
            ChunksPerSide = metrics.CellsPerSide >> CellsPerChunkShift;
        }

        /// <summary>Chunks per side.</summary>
        public int ChunksPerSide { get; }

        /// <summary>Chunks in the map.</summary>
        public int ChunkCount => ChunksPerSide * ChunksPerSide;

        /// <summary>The chunk that holds <paramref name="cell"/> (wrapped).</summary>
        public int ChunkIndexOf(CellCoord cell)
        {
            CellCoord wrapped = _metrics.WrapCell(cell.X, cell.Z);
            return (wrapped.X >> CellsPerChunkShift) + ((wrapped.Z >> CellsPerChunkShift) * ChunksPerSide);
        }

        /// <summary>The first cell of chunk <paramref name="chunkIndex"/>.</summary>
        public CellCoord OriginOf(int chunkIndex) =>
            new CellCoord((chunkIndex % ChunksPerSide) << CellsPerChunkShift, (chunkIndex / ChunksPerSide) << CellsPerChunkShift);

        /// <summary>The cells of chunk <paramref name="chunkIndex"/>.</summary>
        public CellRegion RegionOf(int chunkIndex) => new CellRegion(OriginOf(chunkIndex), CellsPerChunk, CellsPerChunk, _metrics);

        /// <summary>
        /// Writes the chunks <paramref name="region"/> touches into <paramref name="output"/> (each once, row by row
        /// from the region's origin, wrapping) and returns how many. <paramref name="output"/> needs room for
        /// <see cref="ChunkCount"/>. 0 B.
        /// </summary>
        public int ChunksTouching(CellRegion region, Span<int> output)
        {
            if (region.Count == 0)
            {
                return 0;
            }

            int firstX = region.Origin.X >> CellsPerChunkShift;
            int firstZ = region.Origin.Z >> CellsPerChunkShift;
            int lastX = (region.Origin.X + region.Width - 1) >> CellsPerChunkShift;
            int lastZ = (region.Origin.Z + region.Height - 1) >> CellsPerChunkShift;
            int countX = Math.Min(lastX - firstX + 1, ChunksPerSide);
            int countZ = Math.Min(lastZ - firstZ + 1, ChunksPerSide);

            int count = 0;
            for (int dz = 0; dz < countZ; dz++)
            {
                int z = (firstZ + dz) % ChunksPerSide;
                for (int dx = 0; dx < countX; dx++)
                {
                    output[count++] = ((firstX + dx) % ChunksPerSide) + (z * ChunksPerSide);
                }
            }

            return count;
        }
    }
}
