namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Heights of a cell's four corners, read once: <see cref="H00"/> = (x, z), <see cref="H10"/> = (x + 1, z),
    /// <see cref="H01"/> = (x, z + 1), <see cref="H11"/> = (x + 1, z + 1), wrapping at the map edges.
    /// </summary>
    public readonly struct CellCorners
    {
        /// <summary>Height of the cell's own point (x, z).</summary>
        public readonly int H00;

        /// <summary>Height of the point (x + 1, z).</summary>
        public readonly int H10;

        /// <summary>Height of the point (x, z + 1).</summary>
        public readonly int H01;

        /// <summary>Height of the point (x + 1, z + 1).</summary>
        public readonly int H11;

        /// <summary>Corners from their four heights.</summary>
        public CellCorners(int h00, int h10, int h01, int h11)
        {
            H00 = h00;
            H10 = h10;
            H01 = h01;
            H11 = h11;
        }

        /// <summary>The corners of cell (<paramref name="x"/>, <paramref name="z"/>), wrapped.</summary>
        public static CellCorners Of(HeightLayer heights, int x, int z) =>
            new CellCorners(heights[x, z], heights[x + 1, z], heights[x, z + 1], heights[x + 1, z + 1]);
    }
}
