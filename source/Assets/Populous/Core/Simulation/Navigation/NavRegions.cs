using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Connected regions of one layer (plan F7.3, D5): every usable node belongs to one region (an island; a sea or a
    /// lake). Each 16 × 16-node block is flood-filled on its own (4 neighbours plus diagonals with both sides open, like the
    /// planner), giving local labels. The links between labels across each block's east and north borders are kept per
    /// block and found again only around the blocks a refresh relabels (plan F18.1 P3); a union-find over those links,
    /// rebuilt for the whole map on every refresh (a few operations per block), joins them, so both joins and splits are
    /// exact. A region is named by its smallest key (block × 256 + local label); 0 = not usable. Answers "reachable?" in
    /// O(1), the closest reachable node and, on water, the nearest shore node. No allocation after construction.
    /// </summary>
    public sealed class NavRegions : IStateHashable
    {
        private const int LabelsPerBlock = 256;

        // Links a block keeps: its east column (east, north-east, south-east) and north row (north, north-east, north-west).
        private const int MaxLinks = 6 * NavMetrics.BlockSize;
        private const int KeyBits = 23;
        private const int KeyMask = (1 << KeyBits) - 1;

        private static readonly int[] StepX = { 1, 0, -1, 0, 1, -1, -1, 1 };
        private static readonly int[] StepZ = { 0, 1, 0, -1, 1, 1, -1, -1 };

        private readonly NavGrid _grid;
        private readonly byte[] _labels;
        private readonly int[] _labelCount;
        private readonly int[] _parent;
        private readonly int[] _root;
        private readonly int[] _links;
        private readonly int[] _linkCount;
        private readonly BlockRange _relink;
        private readonly int[] _compact;
        private readonly int[] _keyOfCompact;
        private readonly int[] _stack = new int[NavMetrics.BlockSize * NavMetrics.BlockSize];
        private readonly byte[] _oldLabels = new byte[NavMetrics.BlockSize * NavMetrics.BlockSize];

        /// <summary>Regions of <paramref name="grid"/>, built at once.</summary>
        public NavRegions(NavGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            NavMetrics m = grid.Metrics;
            _labels = new byte[m.NodeCount];
            _labelCount = new int[m.BlockCount];
            int keys = m.BlockCount * LabelsPerBlock;
            if (keys > KeyMask)
            {
                throw new ArgumentException("the map has too many navigation blocks for the region keys", nameof(grid));
            }

            _parent = new int[keys];
            _root = new int[keys];
            _links = new int[m.BlockCount * MaxLinks];
            _linkCount = new int[m.BlockCount];
            _relink = new BlockRange(m);
            _compact = new int[keys];
            _keyOfCompact = new int[keys];
            Rebuild();
        }

        /// <summary>The grid the regions are made of.</summary>
        public NavGrid Grid => _grid;

        /// <summary>Grows every time a refresh changes which nodes are joined.</summary>
        public int Version { get; private set; }

        /// <summary>Number of regions.</summary>
        public int RegionCount { get; private set; }

        /// <summary>The region of <paramref name="node"/> (its smallest key), or 0 when the layer cannot use the node.</summary>
        public int RegionOf(int node)
        {
            int label = _labels[node];
            return label == 0 ? 0 : _root[(_grid.Metrics.BlockOf(node) * LabelsPerBlock) + label];
        }

        /// <summary>A dense index of a region, 0 … <see cref="RegionCount"/> − 1 (−1 for 0).</summary>
        public int CompactIndex(int region) => region <= 0 ? -1 : _compact[region];

        /// <summary>The region of a dense index (the inverse of <see cref="CompactIndex"/>).</summary>
        public int RegionAt(int compactIndex) => _keyOfCompact[compactIndex];

        /// <summary>True when both nodes are usable and in the same region.</summary>
        public bool AreConnected(int a, int b)
        {
            int region = RegionOf(a);
            return region != 0 && region == RegionOf(b);
        }

        /// <summary>
        /// The region a node with the medium belongs to: its own if usable; otherwise, for a node inside the hull's band
        /// along a coast, the region of the nearest usable node within the hull clearance + 1 (smallest key on a tie); 0 if
        /// none or the medium is not there. Lets a vessel's region own the shore nodes it moors at (D14).
        /// </summary>
        public int AttachedRegion(int node)
        {
            int own = RegionOf(node);
            if (own != 0 || !_grid.HasMedium(node))
            {
                return own;
            }

            NavMetrics m = _grid.Metrics;
            int x = m.X(node);
            int z = m.Z(node);
            int reach = _grid.MinClearance + 1;
            for (int r = 1; r <= reach; r++)
            {
                int best = 0;
                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(m, x, z, r, i);
                    int region = RegionOf(n);
                    if (region != 0 && (best == 0 || region < best))
                    {
                        best = region;
                    }
                }

                if (best != 0)
                {
                    return best;
                }
            }

            return 0;
        }

        /// <summary>
        /// The node of <paramref name="from"/>'s region closest to <paramref name="goal"/> (octile, then lowest index):
        /// <paramref name="goal"/> itself when connected. Searches rings around the goal up to <paramref name="maxRingNodes"/>,
        /// then every block of the region. −1 when <paramref name="from"/> is not usable.
        /// </summary>
        public int ClosestReachable(int from, int goal, int maxRingNodes) =>
            Closest(RegionOf(from), goal, maxRingNodes, shore: false);

        /// <summary>
        /// Water layers (D14): the node closest to <paramref name="goal"/> that has the medium, touches a land node and is
        /// attached to <paramref name="from"/>'s region (<see cref="AttachedRegion"/>). −1 when there is none.
        /// </summary>
        public int ClosestShoreNode(int from, int goal, int maxRingNodes) =>
            Closest(AttachedRegion(from), goal, maxRingNodes, shore: true);

        /// <summary>True when <paramref name="node"/> has the medium and one of its eight neighbours is land without it.</summary>
        public bool IsShoreNode(int node)
        {
            if (!_grid.HasMedium(node))
            {
                return false;
            }

            NavMetrics m = _grid.Metrics;
            int x = m.X(node);
            int z = m.Z(node);
            for (int d = 0; d < 8; d++)
            {
                int n = m.Wrap(x + StepX[d], z + StepZ[d]);
                if ((_grid.FlagsOf(n) & (NavNodeFlags.Land | NavNodeFlags.Usable)) == NavNodeFlags.Land)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Labels every block again and joins them.</summary>
        public void Rebuild()
        {
            for (int block = 0; block < _labelCount.Length; block++)
            {
                LabelBlock(block);
            }

            for (int block = 0; block < _labelCount.Length; block++)
            {
                FindLinks(block);
            }

            Join();
            Version++;
        }

        /// <summary>
        /// Labels the blocks of <paramref name="touched"/> again, finds the links around them again and rebuilds the join
        /// for the whole map. Returns true (and bumps <see cref="Version"/>) when the regions changed.
        /// </summary>
        public bool Refresh(BlockRange touched) => Refresh(touched, null);

        /// <summary><see cref="Refresh(BlockRange)"/>, timing labelling and joining with <paramref name="probe"/> (plan F18.1 P3).</summary>
        public bool Refresh(BlockRange touched, Diagnostics.ISimProbe probe)
        {
            if (touched == null)
            {
                throw new ArgumentNullException(nameof(touched));
            }

            if (touched.Count == 0)
            {
                return false;
            }

            bool changed = false;
            probe?.Enter(Diagnostics.ProbeSections.NavLabel);
            for (int block = touched.Next(-1); block >= 0; block = touched.Next(block))
            {
                changed |= LabelBlock(block);
            }

            if (!changed)
            {
                // Same labels everywhere: a node's label is 0 exactly when it is not usable, so the links (labels and usable
                // nodes) and the join are the same too.
                probe?.Exit(Diagnostics.ProbeSections.NavLabel);
                return false;
            }

            // A block's links read its own labels and those of the blocks east, north, north-east, south-east and
            // north-west of it: a relabelled block changes its own links and its eight neighbours'.
            _relink.Clear();
            _relink.AddGrown(touched);
            for (int block = _relink.Next(-1); block >= 0; block = _relink.Next(block))
            {
                FindLinks(block);
            }

            probe?.Exit(Diagnostics.ProbeSections.NavLabel);
            probe?.Enter(Diagnostics.ProbeSections.NavJoin);
            Join();
            probe?.Exit(Diagnostics.ProbeSections.NavJoin);
            if (changed)
            {
                Version++;
            }

            return changed;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Version);
            hasher.Add(RegionCount);
        }

        private int Closest(int region, int goal, int maxRingNodes, bool shore)
        {
            if (region == 0)
            {
                return -1;
            }

            NavMetrics m = _grid.Metrics;
            int gx = m.X(goal);
            int gz = m.Z(goal);
            int best = -1;
            int bestDistance = int.MaxValue;
            int rings = Math.Min(maxRingNodes, m.NodesPerSide >> 1);
            for (int r = 0; r <= rings; r++)
            {
                if (best >= 0 && NavMetrics.StraightCost * r > bestDistance)
                {
                    return best;
                }

                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(m, gx, gz, r, i);
                    Consider(n, region, goal, shore, ref best, ref bestDistance);
                }
            }

            if (best >= 0)
            {
                return best;
            }

            // Not near the goal: every node of the blocks that hold the region.
            for (int block = 0; block < _labelCount.Length; block++)
            {
                if (!BlockHolds(block, region))
                {
                    continue;
                }

                int origin = m.BlockOrigin(block);
                for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
                {
                    for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                    {
                        Consider(origin + dx + (dz << m.NodeShift), region, goal, shore, ref best, ref bestDistance);
                    }
                }
            }

            if (shore && best < 0)
            {
                // Shore nodes of the band lie outside the region's own blocks only near a block border: scan the rest.
                for (int n = 0; n < m.NodeCount; n++)
                {
                    Consider(n, region, goal, true, ref best, ref bestDistance);
                }
            }

            return best;
        }

        private void Consider(int node, int region, int goal, bool shore, ref int best, ref int bestDistance)
        {
            bool fits = shore ? IsShoreNode(node) && AttachedRegion(node) == region : RegionOf(node) == region;
            if (!fits)
            {
                return;
            }

            int distance = _grid.Metrics.OctileDistance(node, goal);
            if (distance < bestDistance || (distance == bestDistance && node < best))
            {
                best = node;
                bestDistance = distance;
            }
        }

        private bool BlockHolds(int block, int region)
        {
            int key = block * LabelsPerBlock;
            for (int label = 1; label <= _labelCount[block]; label++)
            {
                if (_root[key + label] == region)
                {
                    return true;
                }
            }

            return false;
        }

        // Flood fill of one block; returns true when any label changed.
        private bool LabelBlock(int block)
        {
            NavMetrics m = _grid.Metrics;
            int origin = m.BlockOrigin(block);
            int x0 = m.X(origin);
            int z0 = m.Z(origin);
            for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
            {
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    int node = origin + dx + (dz << m.NodeShift);
                    _oldLabels[dx + (dz * NavMetrics.BlockSize)] = _labels[node];
                    _labels[node] = 0;
                }
            }

            // Labels are written in the same order every time, so an unchanged block gets the same labels.
            int count = 0;
            for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
            {
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    int seed = origin + dx + (dz << m.NodeShift);
                    if (_labels[seed] != 0 || !_grid.IsUsable(seed))
                    {
                        continue;
                    }

                    count++;
                    _labels[seed] = (byte)count;
                    int top = 0;
                    _stack[top++] = seed;
                    while (top > 0)
                    {
                        int node = _stack[--top];
                        int x = m.X(node);
                        int z = m.Z(node);
                        for (int d = 0; d < 8; d++)
                        {
                            int nx = x + StepX[d];
                            int nz = z + StepZ[d];
                            if (((nx - x0) & m.NodeMask) >= NavMetrics.BlockSize || ((nz - z0) & m.NodeMask) >= NavMetrics.BlockSize)
                            {
                                continue;
                            }

                            int next = m.Wrap(nx, nz);
                            if (_labels[next] != 0 || !CanStep(m, x, z, d))
                            {
                                continue;
                            }

                            _labels[next] = (byte)count;
                            _stack[top++] = next;
                        }
                    }
                }
            }

            bool changed = _labelCount[block] != count;
            for (int dz = 0; dz < NavMetrics.BlockSize && !changed; dz++)
            {
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    if (_oldLabels[dx + (dz * NavMetrics.BlockSize)] != _labels[origin + dx + (dz << m.NodeShift)])
                    {
                        changed = true;
                        break;
                    }
                }
            }

            _labelCount[block] = count;
            return changed;
        }

        /// <summary>True when a mover may step from (x, z) in direction <paramref name="d"/> (0–3 straight, 4–7 diagonal) on this layer.</summary>
        internal bool CanStep(in NavMetrics m, int x, int z, int d)
        {
            int nx = x + StepX[d];
            int nz = z + StepZ[d];
            if (!_grid.IsUsable(m.Wrap(nx, nz)))
            {
                return false;
            }

            return d < 4 || (_grid.IsUsable(m.Wrap(nx, z)) && _grid.IsUsable(m.Wrap(x, nz)));
        }

        // Union-find over every block's links.
        private void Join()
        {
            for (int block = 0; block < _labelCount.Length; block++)
            {
                int key = block * LabelsPerBlock;
                for (int label = 1; label <= _labelCount[block]; label++)
                {
                    _parent[key + label] = key + label;
                }
            }

            for (int block = 0; block < _labelCount.Length; block++)
            {
                int key = block * LabelsPerBlock;
                int at = block * MaxLinks;
                for (int i = 0; i < _linkCount[block]; i++)
                {
                    int link = _links[at + i];
                    Union(key + (link >> KeyBits), link & KeyMask);
                }
            }

            int regions = 0;
            for (int block = 0; block < _labelCount.Length; block++)
            {
                int key = block * LabelsPerBlock;
                for (int label = 1; label <= _labelCount[block]; label++)
                {
                    int root = Find(key + label);
                    _root[key + label] = root;
                    if (root == key + label)
                    {
                        _keyOfCompact[regions] = root;
                        _compact[root] = regions++;
                    }
                }
            }

            RegionCount = regions;
        }

        // The distinct label pairs a block links across its east column and north row (needs current labels).
        private void FindLinks(int block)
        {
            NavMetrics m = _grid.Metrics;
            int origin = m.BlockOrigin(block);
            int x0 = m.X(origin);
            int z0 = m.Z(origin);
            int east = x0 + NavMetrics.BlockSize - 1;
            int north = z0 + NavMetrics.BlockSize - 1;
            _linkCount[block] = 0;
            for (int i = 0; i < NavMetrics.BlockSize; i++)
            {
                // East column: east, north-east, south-east; north row: north, north-east, north-west.
                AddLink(m, block, east, z0 + i, 0);
                AddLink(m, block, east, z0 + i, 4);
                AddLink(m, block, east, z0 + i, 7);
                AddLink(m, block, x0 + i, north, 1);
                AddLink(m, block, x0 + i, north, 4);
                AddLink(m, block, x0 + i, north, 5);
            }
        }

        private void AddLink(in NavMetrics m, int block, int x, int z, int d)
        {
            int node = m.Wrap(x, z);
            int label = _labels[node];
            if (label == 0)
            {
                return;
            }

            int next = m.Wrap(x + StepX[d], z + StepZ[d]);
            int nextLabel = _labels[next];
            int nextBlock = m.BlockOf(next);
            if (nextLabel == 0 || block == nextBlock || !CanStep(m, m.X(node), m.Z(node), d))
            {
                return;
            }

            // label ≤ 255 (a byte) and key < 2^23 (checked in the constructor): fits in 31 bits.
            int link = (label << KeyBits) | ((nextBlock * LabelsPerBlock) + nextLabel);
            int at = block * MaxLinks;
            int count = _linkCount[block];
            for (int i = 0; i < count; i++)
            {
                if (_links[at + i] == link)
                {
                    return;
                }
            }

            _links[at + count] = link;
            _linkCount[block] = count + 1;
        }

        // The smaller root wins, so a region keeps the name of its smallest key (its first node in block order).
        private void Union(int keyA, int keyB)
        {
            int a = Find(keyA);
            int b = Find(keyB);
            if (a == b)
            {
                return;
            }

            if (a < b)
            {
                _parent[b] = a;
            }
            else
            {
                _parent[a] = b;
            }
        }

        private int Find(int key)
        {
            while (_parent[key] != key)
            {
                _parent[key] = _parent[_parent[key]];
                key = _parent[key];
            }

            return key;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_labels);
            writer.AddArray(_labelCount);
            writer.AddArray(_parent);
            writer.AddArray(_root);
            writer.AddArray(_links);
            writer.AddArray(_linkCount);
            writer.AddArray(_compact);
            writer.AddArray(_keyOfCompact);
            writer.Add(Version);
            writer.Add(RegionCount);
            _relink.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_labels.AsSpan());
            reader.ReadArray(_labelCount.AsSpan());
            reader.ReadArray(_parent.AsSpan());
            reader.ReadArray(_root.AsSpan());
            reader.ReadArray(_links.AsSpan());
            reader.ReadArray(_linkCount.AsSpan());
            reader.ReadArray(_compact.AsSpan());
            reader.ReadArray(_keyOfCompact.AsSpan());
            Version = reader.ReadInt();
            RegionCount = reader.ReadInt();
            _relink.ReadState(reader);
        }
    }
}
