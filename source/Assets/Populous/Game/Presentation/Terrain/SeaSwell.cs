using System;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// CPU twin of the terrain shader's swell (<c>WaveHeight</c> in Terrain.shader): a point whose own cell is not land (so the
    /// point and its eight neighbours are at sea level) is drawn at <c>(wave(t + k) + wave(−t + k + 76)) &gt;&gt; 3</c> height
    /// units, with <c>k = z · 4096 + x · 16</c> and <c>t = step · 257</c>; any other point keeps its ground height. The rule
    /// depends on the point alone, so every cell that shares it moves it alike and the mesh never cracks. Used by picking, so
    /// the mouse meets the sea where it is drawn. Stateless apart from the wave map; 0 B per call.
    /// </summary>
    public sealed class SeaSwell
    {
        /// <summary>Bytes of the wave map (256 × 256).</summary>
        public const int MapSize = 65536;

        /// <summary>The vertex light value on land and on unswelled points.</summary>
        public const int NeutralLight = 32;

        private readonly byte[] _waves;

        /// <summary>A swell over the world's wave map (copied).</summary>
        /// <exception cref="ArgumentException">The map is not 256 × 256.</exception>
        public SeaSwell(ReadOnlySpan<byte> waveMap)
        {
            if (waveMap.Length != MapSize)
            {
                throw new ArgumentException("the wave map is 256 x 256 bytes", nameof(waveMap));
            }

            _waves = waveMap.ToArray();
        }

        /// <summary>
        /// The drawn height of the point (<paramref name="x"/>, <paramref name="z"/>) at water step
        /// <paramref name="step"/>, or false (and the ground height) when the point is not swelled.
        /// </summary>
        public bool TryHeightAt(MapGrid grid, int x, int z, int step, out int height)
        {
            if (!IsSwelled(grid, x, z))
            {
                height = grid.Heights[x & grid.Metrics.CellMask, z & grid.Metrics.CellMask];
                return false;
            }

            height = Sum(grid, x, z, step) >> 3;
            return true;
        }

        /// <summary>
        /// The vertex light value L of the point (<paramref name="x"/>, <paramref name="z"/>) at water step
        /// <paramref name="step"/>: <c>(sum &gt;&gt; 4) + 16</c> within 1 … 63 on a swelled point, <see cref="NeutralLight"/>
        /// elsewhere. CPU twin of the terrain shader's <c>VertexLight</c>.
        /// </summary>
        public int LightAt(MapGrid grid, int x, int z, int step)
        {
            if (!IsSwelled(grid, x, z))
            {
                return NeutralLight;
            }

            int light = (Sum(grid, x, z, step) >> 4) + 16;
            return light < 1 ? 1 : light > 63 ? 63 : light;
        }

        /// <summary>True when the point (<paramref name="x"/>, <paramref name="z"/>) swells: its own cell is not land.</summary>
        public static bool IsSwelled(MapGrid grid, int x, int z) => (grid.Cells[x, z].Shore & ShoreShape.LandHere) == 0;

        private int Sum(MapGrid grid, int x, int z, int step)
        {
            int mask = grid.Metrics.CellMask;
            int k = (((z & mask) * 4096) + ((x & mask) * 16)) & 65535;
            int t = (step & 0xFFFF) * 257;
            return Wave(t + k) + Wave(-t + k + 76);
        }

        private int Wave(int k) => _waves[k & 65535];

    }
}
