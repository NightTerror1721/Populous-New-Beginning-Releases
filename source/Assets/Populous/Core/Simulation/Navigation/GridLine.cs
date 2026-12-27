namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Straight lines between node centres on the wrapped grid (the shorter way round), visiting every node the line
    /// touches (supercover). Where the line passes exactly through a corner both side nodes must be clear, so a straight
    /// leg never cuts a corner the grid search would not.
    /// </summary>
    public static class GridLine
    {
        /// <summary>
        /// True when every node on the line from <paramref name="fromNode"/> to <paramref name="toNode"/> has the layer's medium
        /// and a clearance of at least <paramref name="margin"/>.
        /// </summary>
        public static bool IsClear(NavGrid grid, int fromNode, int toNode, byte margin)
        {
            NavMetrics m = grid.Metrics;
            int x = m.X(fromNode);
            int z = m.Z(fromNode);
            int dx = m.Delta(x, m.X(toNode));
            int dz = m.Delta(z, m.Z(toNode));
            int nx = dx < 0 ? -dx : dx;
            int nz = dz < 0 ? -dz : dz;
            int sx = dx < 0 ? -1 : 1;
            int sz = dz < 0 ? -1 : 1;
            if (!Clear(grid, m.Wrap(x, z), margin))
            {
                return false;
            }

            int ix = 0;
            int iz = 0;
            while (ix < nx || iz < nz)
            {
                long decision = ((1L + (2 * ix)) * nz) - ((1L + (2 * iz)) * nx);
                if (decision == 0)
                {
                    // Through a corner: both side nodes, then the diagonal one.
                    if (!Clear(grid, m.Wrap(x + sx, z), margin) || !Clear(grid, m.Wrap(x, z + sz), margin))
                    {
                        return false;
                    }

                    x += sx;
                    z += sz;
                    ix++;
                    iz++;
                }
                else if (decision < 0)
                {
                    x += sx;
                    ix++;
                }
                else
                {
                    z += sz;
                    iz++;
                }

                if (!Clear(grid, m.Wrap(x, z), margin))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True when the line from <paramref name="fromNode"/> to <paramref name="toNode"/> touches a block of <paramref name="blocks"/>.</summary>
        public static bool Touches(in NavMetrics m, int fromNode, int toNode, BlockRange blocks)
        {
            int x = m.X(fromNode);
            int z = m.Z(fromNode);
            int dx = m.Delta(x, m.X(toNode));
            int dz = m.Delta(z, m.Z(toNode));
            int nx = dx < 0 ? -dx : dx;
            int nz = dz < 0 ? -dz : dz;
            int sx = dx < 0 ? -1 : 1;
            int sz = dz < 0 ? -1 : 1;
            if (blocks.Contains(m.BlockOf(m.Wrap(x, z))))
            {
                return true;
            }

            int ix = 0;
            int iz = 0;
            while (ix < nx || iz < nz)
            {
                long decision = ((1L + (2 * ix)) * nz) - ((1L + (2 * iz)) * nx);
                if (decision == 0)
                {
                    if (blocks.Contains(m.BlockOf(m.Wrap(x + sx, z))) || blocks.Contains(m.BlockOf(m.Wrap(x, z + sz))))
                    {
                        return true;
                    }

                    x += sx;
                    z += sz;
                    ix++;
                    iz++;
                }
                else if (decision < 0)
                {
                    x += sx;
                    ix++;
                }
                else
                {
                    z += sz;
                    iz++;
                }

                if (blocks.Contains(m.BlockOf(m.Wrap(x, z))))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Clear(NavGrid grid, int node, byte margin) => grid.HasMedium(node) && grid.Clearance(node) >= margin;
    }
}
