using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Heights under one node. A node is a quarter of its cell; it lies in one of the cell's two triangles or across the split
    /// diagonal (then in both). <see cref="Range"/> reads the corners of every triangle the node touches, like the original's
    /// half-cell walk test.
    /// </summary>
    public static class NodeTriangle
    {
        /// <summary>Lowest and highest corner height of the triangles under <paramref name="node"/>.</summary>
        public static void Range(MapGrid map, in NavMetrics metrics, int node, out int min, out int max)
        {
            int nx = metrics.X(node);
            int nz = metrics.Z(node);
            int cx = nx >> 1;
            int cz = nz >> 1;
            CellCorners c = CellCorners.Of(map.Heights, cx, cz);
            int qx = nx & 1;
            int qz = nz & 1;
            bool anti = map.Cells[cx, cz].IsAntiDiagonal;

            // Main diagonal (00–11): quadrant (1,0) is in the triangle 00-10-11 only, (0,1) in 00-01-11 only, the others in both.
            // Anti-diagonal (10–01): quadrant (0,0) is in 00-10-01 only, (1,1) in 11-01-10 only, the others in both.
            if (!anti && qx != qz)
            {
                int third = qx == 1 ? c.H10 : c.H01;
                MinMax3(c.H00, third, c.H11, out min, out max);
            }
            else if (anti && qx == qz)
            {
                int third = qx == 0 ? c.H00 : c.H11;
                MinMax3(c.H10, c.H01, third, out min, out max);
            }
            else
            {
                MinMax3(c.H00, c.H10, c.H01, out min, out max);
                if (c.H11 < min)
                {
                    min = c.H11;
                }

                if (c.H11 > max)
                {
                    max = c.H11;
                }
            }
        }

        private static void MinMax3(int a, int b, int c, out int min, out int max)
        {
            min = a < b ? a : b;
            max = a < b ? b : a;
            if (c < min)
            {
                min = c;
            }

            if (c > max)
            {
                max = c;
            }
        }

        /// <summary>Common flags: <see cref="NavNodeFlags.Land"/> (centre above sea level), <see cref="NavNodeFlags.NoAccess"/>, <see cref="NavNodeFlags.Structure"/> and <see cref="NavNodeFlags.Obstacle"/>.</summary>
        public static NavNodeFlags SurfaceFlags(MapGrid map, in NavMetrics metrics, int node)
        {
            NavNodeFlags flags = NavNodeFlags.None;
            if (new TerrainSampler(map).HeightAt(metrics.CenterOf(node)) > 0)
            {
                flags |= NavNodeFlags.Land;
            }

            CellCoord cell = metrics.CellOfNode(node);
            CellTerrainFlags cellFlags = map.Cells[cell].Flags;
            if ((cellFlags & CellTerrainFlags.NoAccess) != 0)
            {
                flags |= NavNodeFlags.NoAccess;
            }

            if ((cellFlags & CellTerrainFlags.Structure) != 0)
            {
                flags |= NavNodeFlags.Structure;
            }

            if ((cellFlags & CellTerrainFlags.Obstacle) != 0)
            {
                flags |= NavNodeFlags.Obstacle;
            }

            return flags;
        }
    }
}
