namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Where a mover standing on a node its layer cannot use (a slope edge, just out of a building, a cliff raised under it)
    /// starts its route: the usable node it reaches by the escape walk (<c>MoveRules</c>: off an unusable node any step onto
    /// the medium is allowed), searched breadth-first over the medium's unusable nodes up to <see cref="RadiusNodes"/> out.
    /// A node of the preferred region (the goal's) wins over a nearer one of another region, so a person on a steep band
    /// between two lands walks off on the goal's side. With no escape node it falls back to the nearest usable node within
    /// <see cref="FallbackNodes"/> (a body inside a building's footprint). Every caller (order check, path service, planner,
    /// goal snapping) resolves the start the same way (navigation stalls C2, C4). No allocation after construction.
    /// </summary>
    public sealed class StartResolver
    {
        /// <summary>Most nodes (Chebyshev) the escape walk searches out.</summary>
        public const int RadiusNodes = 8;

        /// <summary>Ring radius of the plain nearest-usable fallback.</summary>
        public const int FallbackNodes = 4;

        private const int Side = (2 * RadiusNodes) + 1;

        private readonly NavGrid _grid;
        private readonly NavRegions _regions;
        private readonly bool _land;
        private readonly byte[] _stamp = new byte[Side * Side];
        private readonly int[] _queue = new int[Side * Side];

        /// <summary>A resolver over <paramref name="grid"/>; <paramref name="land"/> walks over land nodes, else over the medium.</summary>
        public StartResolver(NavGrid grid, NavRegions regions, bool land)
        {
            _grid = grid;
            _regions = regions;
            _land = land;
        }

        /// <summary>
        /// The node a route from <paramref name="node"/> starts at: itself when usable; else the escape node (of
        /// <paramref name="preferredRegion"/> first when not 0, then the nearest, then the lowest index); else the nearest
        /// usable node within <see cref="FallbackNodes"/>; −1 when there is none.
        /// </summary>
        public int Resolve(int node, int preferredRegion)
        {
            if (_grid.IsUsable(node))
            {
                return node;
            }

            NavMetrics m = _grid.Metrics;
            int cx = m.X(node);
            int cz = m.Z(node);
            // Scratch of this call only (cleared each time: nothing to save, plan F17.3).
            System.Array.Clear(_stamp, 0, _stamp.Length);

            int head = 0;
            int tail = 0;
            int centre = (RadiusNodes * Side) + RadiusNodes;
            _stamp[centre] = 1;
            _queue[tail++] = centre;
            int best = -1;
            bool bestPreferred = false;
            int bestDistance = int.MaxValue;
            while (head < tail)
            {
                int at = _queue[head++];
                int ax = (at % Side) - RadiusNodes;
                int az = (at / Side) - RadiusNodes;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ox = ax + dx;
                        int oz = az + dz;
                        if ((dx == 0 && dz == 0) || ox < -RadiusNodes || ox > RadiusNodes || oz < -RadiusNodes || oz > RadiusNodes)
                        {
                            continue;
                        }

                        int w = ((oz + RadiusNodes) * Side) + ox + RadiusNodes;
                        if (_stamp[w] != 0)
                        {
                            continue;
                        }

                        _stamp[w] = 1;
                        int n = m.Wrap(cx + ox, cz + oz);
                        if (_grid.IsUsable(n))
                        {
                            bool preferred = preferredRegion != 0 && _regions.RegionOf(n) == preferredRegion;
                            int d = m.OctileDistance(n, node);
                            if (best < 0 || (preferred && !bestPreferred)
                                || (preferred == bestPreferred && (d < bestDistance || (d == bestDistance && n < best))))
                            {
                                best = n;
                                bestPreferred = preferred;
                                bestDistance = d;
                            }
                        }
                        else if (Passable(n))
                        {
                            _queue[tail++] = w;
                        }
                    }
                }
            }

            return best >= 0 ? best : Nearest(node);
        }

        /// <summary>The region a route from <paramref name="node"/> starts in (0 when it has no start).</summary>
        public int RegionFrom(int node, int preferredRegion)
        {
            int start = Resolve(node, preferredRegion);
            return start >= 0 ? _regions.RegionOf(start) : 0;
        }

        private bool Passable(int node)
        {
            NavNodeFlags flags = _grid.FlagsOf(node);
            if (!_land)
            {
                return (flags & NavNodeFlags.Usable) != 0;
            }

            return (flags & NavNodeFlags.Land) != 0 && (flags & (NavNodeFlags.Structure | NavNodeFlags.Obstacle)) == 0;
        }

        private int Nearest(int node)
        {
            NavMetrics m = _grid.Metrics;
            int x = m.X(node);
            int z = m.Z(node);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int r = 1; r <= FallbackNodes; r++)
            {
                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(m, x, z, r, i);
                    int d = m.OctileDistance(n, node);
                    if (_grid.IsUsable(n) && (d < bestDistance || (d == bestDistance && n < best)))
                    {
                        best = n;
                        bestDistance = d;
                    }
                }
            }

            return best;
        }
    }
}
