using System;
using Populous.Core.Spatial;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// How wide the open land is across a point (construction avoids narrow passages): along the four axes (two straight,
    /// two diagonal), the run of land nodes that are neither sea, too steep nor no-access, both ways; the narrowest axis,
    /// in cells. Buildings and blocking scenery count as open (they can go; a dense base is not a passage). At most
    /// 4 × 2 × 2·maxCells node reads, no allocation.
    /// </summary>
    public static class PassageWidth
    {
        private static readonly int[] AxisX = { 1, 0, 1, 1 };
        private static readonly int[] AxisZ = { 0, 1, 1, -1 };

        /// <summary>Width of the narrowest axis through <paramref name="centre"/>, in cells, capped at <paramref name="maxCells"/>.</summary>
        public static int Cells(NavGrid land, WorldCoord centre, int maxCells)
        {
            if (land == null || maxCells <= 0)
            {
                return maxCells;
            }

            NavMetrics nav = land.Metrics;
            int node = nav.NodeOf(centre);
            int x = nav.X(node);
            int z = nav.Z(node);
            int best = maxCells;
            for (int axis = 0; axis < AxisX.Length; axis++)
            {
                bool diagonal = AxisX[axis] != 0 && AxisZ[axis] != 0;
                int step = diagonal ? NavMetrics.DiagonalCost : NavMetrics.StraightCost;

                // Nodes are half cells: a width of maxCells cells is 2·maxCells straight nodes.
                int limit = ((2 * maxCells * NavMetrics.StraightCost) + step - 1) / step;
                int run = 1 + Run(land, nav, x, z, AxisX[axis], AxisZ[axis], limit) + Run(land, nav, x, z, -AxisX[axis], -AxisZ[axis], limit);
                int cells = run * step / (2 * NavMetrics.StraightCost);
                best = Math.Min(best, cells);
            }

            return best;
        }

        /// <summary>True when <paramref name="node"/> is land a walker could cross once any building on it is gone.</summary>
        public static bool IsOpen(NavGrid land, int node)
        {
            NavNodeFlags flags = land.FlagsOf(node);
            return (flags & NavNodeFlags.Land) != 0 && (flags & (NavNodeFlags.Steep | NavNodeFlags.NoAccess)) == 0;
        }

        private static int Run(NavGrid land, in NavMetrics nav, int x, int z, int dx, int dz, int limit)
        {
            int run = 0;
            while (run < limit && IsOpen(land, nav.Wrap(x + ((run + 1) * dx), z + ((run + 1) * dz))))
            {
                run++;
            }

            return run;
        }
    }
}
