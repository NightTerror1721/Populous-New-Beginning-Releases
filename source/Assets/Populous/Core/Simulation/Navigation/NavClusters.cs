using System;
using Populous.Core.Collections;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// The abstract graph of one layer for hierarchical search (plan F7.5, D9). Clusters are the 16 × 16-node blocks.
    /// On each side of a block, every maximal run of usable node pairs straight across the border is a portal; its
    /// entrance on each side is the run's middle node, and the two entrances are linked at cost 10. Entrances of the
    /// same block are linked by the exact shortest route inside the block (Dijkstra over the block's nodes, the same
    /// moves and step costs as the planner, slope costs included). Up to 8 portals per side, 32 entrances per block. Refreshed per changed block (and its
    /// neighbours, which share the borders). A block's intra costs are computed when first read after a change (plan F18.1
    /// P3): they depend only on the grid, so the value is the same whenever it is computed, and a block that changes every
    /// tick costs nothing until a search crosses it. No allocation after construction.
    /// </summary>
    public sealed class NavClusters : IStateHashable
    {
        /// <summary>Most portals on one side of a block (16 nodes, runs separated by at least one gap).</summary>
        public const int PortalsPerSide = 8;

        /// <summary>Most entrances of a block.</summary>
        public const int EntrancesPerBlock = 4 * PortalsPerSide;

        /// <summary>Cost between two entrances with no route inside the block.</summary>
        public const ushort NoRoute = ushort.MaxValue;

        private const int Size = NavMetrics.BlockSize;
        private const int BlockNodes = Size * Size;

        // Sides: 0 = east (+x), 1 = north (+z), 2 = west (−x), 3 = south (−z).
        private static readonly int[] SideX = { 1, 0, -1, 0 };
        private static readonly int[] SideZ = { 0, 1, 0, -1 };
        private static readonly int[] StepX = { 1, 0, -1, 0, 1, -1, -1, 1 };
        private static readonly int[] StepZ = { 0, 1, 0, -1, 1, 1, -1, -1 };

        private readonly NavGrid _grid;
        private readonly NavMetrics _m;
        private readonly int[] _entranceNode;
        private readonly byte[] _sideCount;
        private readonly ushort[] _intra;
        private readonly bool[] _intraStale;
        private readonly int[] _dist = new int[BlockNodes];
        private readonly IntMinHeap _heap = new IntMinHeap(BlockNodes * 4);
        private readonly BlockRange _touched;
        private readonly int[] _oldEntrances = new int[EntrancesPerBlock];
        private readonly byte[] _oldSides = new byte[4];
        private readonly SlopeCosts _slope;
        private int _version;

        /// <summary>Clusters of <paramref name="grid"/>, built at once; with <paramref name="slope"/> the intra-block costs are slope costs.</summary>
        public NavClusters(NavGrid grid, SlopeCosts slope = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _slope = slope;
            _m = grid.Metrics;
            _entranceNode = new int[_m.BlockCount * EntrancesPerBlock];
            _sideCount = new byte[_m.BlockCount * 4];
            _intra = new ushort[_m.BlockCount * EntrancesPerBlock * EntrancesPerBlock];
            _intraStale = new bool[_m.BlockCount];
            _touched = new BlockRange(_m);
            Rebuild();
        }

        /// <summary>The grid the clusters are made of.</summary>
        public NavGrid Grid => _grid;

        /// <summary>Total entrances (portal sides) of the layer.</summary>
        public int PortalCount { get; private set; }

        /// <summary>Grows on every refresh that changed something.</summary>
        public int Version => _version;

        /// <summary>The cluster (block) of a node.</summary>
        public int ClusterOf(int node) => _m.BlockOf(node);

        /// <summary>Entrances on side <paramref name="side"/> (0 E, 1 N, 2 W, 3 S) of <paramref name="block"/>.</summary>
        public int SideEntrances(int block, int side) => _sideCount[(block * 4) + side];

        /// <summary>Node of entrance <paramref name="entrance"/> (block × 32 + side × 8 + index).</summary>
        public int EntranceNode(int entrance) => _entranceNode[entrance];

        /// <summary>True when the entrance id exists in its block.</summary>
        public bool IsEntrance(int entrance)
        {
            int block = entrance / EntrancesPerBlock;
            int local = entrance % EntrancesPerBlock;
            return (local % PortalsPerSide) < _sideCount[(block * 4) + (local / PortalsPerSide)];
        }

        /// <summary>The entrance on the other side of the same portal.</summary>
        public int Partner(int entrance)
        {
            int block = entrance / EntrancesPerBlock;
            int local = entrance % EntrancesPerBlock;
            int side = local / PortalsPerSide;
            int k = local % PortalsPerSide;
            int bx = block & (_m.BlocksPerSide - 1);
            int bz = block >> _m.BlockShift;
            int other = _m.WrapBlock(bx + SideX[side], bz + SideZ[side]);
            return (other * EntrancesPerBlock) + (((side + 2) & 3) * PortalsPerSide) + k;
        }

        /// <summary>
        /// Cost of the shortest route inside the block between two of its entrances (local indices), or <see cref="NoRoute"/>.
        /// Computes the block's costs first when a refresh marked them stale, so it writes scratch state: call it from the
        /// simulation thread only (not from a view or a worker).
        /// </summary>
        public ushort IntraCost(int block, int fromLocal, int toLocal)
        {
            if (_intraStale[block])
            {
                _intraStale[block] = false;
                ComputeIntra(block);
            }

            return _intra[(((block * EntrancesPerBlock) + fromLocal) * EntrancesPerBlock) + toLocal];
        }

        /// <summary>Recomputes every portal and every intra-block cost.</summary>
        public void Rebuild()
        {
            for (int block = 0; block < _m.BlockCount; block++)
            {
                FindPortals(block);
            }

            Array.Fill(_intraStale, true);
            CountPortals();
            _version++;
        }

        /// <summary>
        /// Finds the portals of <paramref name="blocks"/> and their neighbours again (borders are shared) and marks for
        /// recomputing the intra-block costs of the blocks of <paramref name="blocks"/> and of every neighbour whose portals
        /// moved: a neighbour's costs depend only on its own nodes and entrances (plan F18.1 P3).
        /// </summary>
        public void Refresh(BlockRange blocks)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            if (blocks.Count == 0)
            {
                return;
            }

            _touched.Clear();
            _touched.AddGrown(blocks);
            for (int block = _touched.Next(-1); block >= 0; block = _touched.Next(block))
            {
                if (FindPortalsChanged(block) || blocks.Contains(block))
                {
                    _intraStale[block] = true;
                }
            }

            CountPortals();
            _version++;
        }

        /// <summary>
        /// Shortest in-block cost from <paramref name="node"/> to every entrance of its block, written in
        /// <paramref name="costs"/> (32 entries, <see cref="int.MaxValue"/> when unreachable); also the cost to
        /// <paramref name="target"/> if it is in the same block (else <see cref="int.MaxValue"/>).
        /// </summary>
        public int CostsFrom(int node, Span<int> costs, int target) => Costs(node, costs, target, false);

        /// <summary>
        /// Shortest in-block cost from every entrance of the block of <paramref name="node"/> to it, written in
        /// <paramref name="costs"/> (as <see cref="CostsFrom"/>; differs from it only on a layer timed by slope, where uphill
        /// costs more than downhill).
        /// </summary>
        public void CostsTo(int node, Span<int> costs) => Costs(node, costs, -1, true);

        private int Costs(int node, Span<int> costs, int target, bool reverse)
        {
            int block = _m.BlockOf(node);
            Dijkstra(block, node, reverse);
            for (int i = 0; i < EntrancesPerBlock; i++)
            {
                costs[i] = IsEntrance((block * EntrancesPerBlock) + i)
                    ? _dist[Local(_entranceNode[(block * EntrancesPerBlock) + i])]
                    : int.MaxValue;
            }

            return target >= 0 && _m.BlockOf(target) == block ? _dist[Local(target)] : int.MaxValue;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_version);
            hasher.Add(PortalCount);
        }

        private int Local(int node) => (_m.X(node) & (Size - 1)) + ((_m.Z(node) & (Size - 1)) * Size);

        private void CountPortals()
        {
            int count = 0;
            for (int i = 0; i < _sideCount.Length; i++)
            {
                count += _sideCount[i];
            }

            PortalCount = count;
        }

        // FindPortals, returning true when the block's entrances (count or node of any) changed.
        private bool FindPortalsChanged(int block)
        {
            int baseIndex = block * EntrancesPerBlock;
            Array.Copy(_entranceNode, baseIndex, _oldEntrances, 0, EntrancesPerBlock);
            Array.Copy(_sideCount, block * 4, _oldSides, 0, 4);
            FindPortals(block);
            for (int side = 0; side < 4; side++)
            {
                int count = _sideCount[(block * 4) + side];
                if (count != _oldSides[side])
                {
                    return true;
                }

                for (int k = 0; k < count; k++)
                {
                    int at = (side * PortalsPerSide) + k;
                    if (_entranceNode[baseIndex + at] != _oldEntrances[at])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Runs of usable pairs across each side; the run's middle node (lower middle) on this side is the entrance.
        private void FindPortals(int block)
        {
            int origin = _m.BlockOrigin(block);
            int x0 = _m.X(origin);
            int z0 = _m.Z(origin);
            for (int side = 0; side < 4; side++)
            {
                int count = 0;
                int runStart = -1;
                for (int i = 0; i <= Size; i++)
                {
                    bool open = false;
                    int here = 0;
                    if (i < Size)
                    {
                        // The border node of this block and the one across, walked in increasing x or z.
                        int hx = side == 0 ? x0 + Size - 1 : side == 2 ? x0 : x0 + i;
                        int hz = side == 1 ? z0 + Size - 1 : side == 3 ? z0 : z0 + i;
                        here = _m.Wrap(hx, hz);
                        int there = _m.Wrap(hx + SideX[side], hz + SideZ[side]);
                        open = _grid.IsUsable(here) && _grid.IsUsable(there);
                    }

                    if (open && runStart < 0)
                    {
                        runStart = i;
                    }
                    else if (!open && runStart >= 0)
                    {
                        int mid = (runStart + i - 1) >> 1;
                        int mx = side == 0 ? x0 + Size - 1 : side == 2 ? x0 : x0 + mid;
                        int mz = side == 1 ? z0 + Size - 1 : side == 3 ? z0 : z0 + mid;
                        if (count < PortalsPerSide)
                        {
                            _entranceNode[(block * EntrancesPerBlock) + (side * PortalsPerSide) + count] = _m.Wrap(mx, mz);
                            count++;
                        }

                        runStart = -1;
                    }
                }

                _sideCount[(block * 4) + side] = (byte)count;
            }
        }

        private void ComputeIntra(int block)
        {
            int baseIndex = block * EntrancesPerBlock;
            for (int i = 0; i < EntrancesPerBlock; i++)
            {
                bool from = IsEntrance(baseIndex + i);
                if (from)
                {
                    Dijkstra(block, _entranceNode[baseIndex + i], false);
                }

                for (int j = 0; j < EntrancesPerBlock; j++)
                {
                    ushort cost = NoRoute;
                    if (from && IsEntrance(baseIndex + j))
                    {
                        int d = _dist[Local(_entranceNode[baseIndex + j])];
                        cost = d == int.MaxValue ? NoRoute : (ushort)Math.Min(d, NoRoute - 1);
                    }

                    _intra[((baseIndex + i) * EntrancesPerBlock) + j] = cost;
                }
            }
        }

        // Shortest costs from one node to every node of its block, inside the block only.
        private void Dijkstra(int block, int source, bool reverse)
        {
            Array.Fill(_dist, int.MaxValue);
            if (!_grid.IsUsable(source))
            {
                return;
            }

            int origin = _m.BlockOrigin(block);
            int x0 = _m.X(origin);
            int z0 = _m.Z(origin);
            _heap.Clear();
            _dist[Local(source)] = 0;
            _heap.Push(0, Local(source));
            while (_heap.Count > 0)
            {
                int local = _heap.Pop(out int d);
                if (d != _dist[local])
                {
                    continue;
                }

                int lx = local & (Size - 1);
                int lz = local / Size;
                for (int s = 0; s < 8; s++)
                {
                    int nx = lx + StepX[s];
                    int nz = lz + StepZ[s];
                    if (nx < 0 || nz < 0 || nx >= Size || nz >= Size)
                    {
                        continue;
                    }

                    if (!_grid.IsUsable(_m.Wrap(x0 + nx, z0 + nz)))
                    {
                        continue;
                    }

                    if (s >= 4 && (!_grid.IsUsable(_m.Wrap(x0 + nx, z0 + lz)) || !_grid.IsUsable(_m.Wrap(x0 + lx, z0 + nz))))
                    {
                        continue;
                    }

                    int next = nx + (nz * Size);
                    int here = _m.Wrap(x0 + lx, z0 + lz);
                    int there = _m.Wrap(x0 + nx, z0 + nz);
                    int cost = d + (_slope != null
                        ? reverse ? _slope.Step(there, here, s >= 4) : _slope.Step(here, there, s >= 4)
                        : s < 4 ? NavMetrics.StraightCost : NavMetrics.DiagonalCost);
                    if (cost < _dist[next])
                    {
                        _dist[next] = cost;
                        _heap.Push(cost, next);
                    }
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            writer.AddArray(_entranceNode);
            writer.AddArray(_sideCount);
            writer.AddArray(_intra);
            writer.AddArray(_intraStale);
            writer.Add(_version);
            writer.Add(PortalCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_entranceNode.AsSpan());
            reader.ReadArray(_sideCount.AsSpan());
            reader.ReadArray(_intra.AsSpan());
            reader.ReadArray(_intraStale.AsSpan());
            _version = reader.ReadInt();
            PortalCount = reader.ReadInt();
        }
    }
}
