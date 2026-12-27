namespace Populous.Simulation.Navigation
{
    /// <summary>Square rings of nodes around a centre, in a fixed order (deterministic nearest-node searches).</summary>
    internal static class NodeRings
    {
        /// <summary>Nodes on the ring of radius <paramref name="r"/>: 1 for r = 0, else 8r.</summary>
        public static int Length(int r) => r == 0 ? 1 : 8 * r;

        /// <summary>The <paramref name="i"/>-th node of the ring of radius <paramref name="r"/> around (x, z), wrapped.</summary>
        public static int Node(in NavMetrics m, int x, int z, int r, int i)
        {
            if (r == 0)
            {
                return m.Wrap(x, z);
            }

            int side = 2 * r;
            int edge = i / side;
            int t = i % side;
            switch (edge)
            {
                case 0: return m.Wrap(x - r + t, z - r);
                case 1: return m.Wrap(x + r, z - r + t);
                case 2: return m.Wrap(x + r - t, z + r);
                default: return m.Wrap(x - r, z + r - t);
            }
        }
    }
}
