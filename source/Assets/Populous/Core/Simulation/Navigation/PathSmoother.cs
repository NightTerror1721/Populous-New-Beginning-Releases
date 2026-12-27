using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Any-angle string pulling (plan F7, D8): from each kept point, the farthest of the next 24 points that a straight line with
    /// the clearance margin reaches becomes the next one. Where no shortcut keeps the margin the grid route's own leg is
    /// kept, so a narrow pass is still crossed. With slope costs a shortcut must also cost no more than the route points it
    /// replaces (a straight line over a hill is shorter but slower). In place; no allocation.
    /// </summary>
    public static class PathSmoother
    {
        /// <summary>Route points tried past the current one for a shortcut (bounds the cost on long routes).</summary>
        public const int LookAhead = 24;

        /// <summary>
        /// Smooths the first <paramref name="count"/> route points of <paramref name="nodes"/> (start excluded, each leg a
        /// straight grid line) and returns the new count.
        /// </summary>
        /// <param name="slope">Slope costs of the layer, or null (shortest is fastest).</param>
        /// <param name="scratch">With <paramref name="slope"/>: at least <paramref name="count"/> + 1 entries for the route's cost prefix.</param>
        public static int Smooth(NavGrid grid, int startNode, Span<int> nodes, int count, byte margin, SlopeCosts slope = null, Span<int> scratch = default)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            bool timed = slope != null && scratch.Length > count;
            if (timed)
            {
                // scratch[j] = cost of the route from the start to point j − 1 (scratch[0] = the start).
                scratch[0] = 0;
                int from = startNode;
                for (int j = 0; j < count; j++)
                {
                    scratch[j + 1] = scratch[j] + slope.Line(from, nodes[j]);
                    from = nodes[j];
                }
            }

            int anchor = startNode;
            int anchorIndex = 0; // in scratch: 0 = start, j + 1 = nodes[j]
            int kept = 0;
            int i = 0;
            while (i < count)
            {
                int next = i;
                for (int k = Math.Min(count - 1, i + LookAhead); k > i; k--)
                {
                    if (GridLine.IsClear(grid, anchor, nodes[k], margin)
                        && (!timed || slope.Line(anchor, nodes[k]) <= scratch[k + 1] - scratch[anchorIndex]))
                    {
                        next = k;
                        break;
                    }
                }

                anchor = nodes[next];
                anchorIndex = next + 1;
                nodes[kept++] = anchor;
                i = next + 1;
            }

            return kept;
        }
    }
}
