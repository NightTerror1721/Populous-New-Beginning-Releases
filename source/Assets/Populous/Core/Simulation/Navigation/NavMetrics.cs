using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Geometry of the navigation grid (plan F7, D1): one node per half cell (256 world units), so a map of N cells has
    /// 2N × 2N nodes. Index = x + (z &lt;&lt; <see cref="NodeShift"/>); both axes wrap by <see cref="NodeMask"/>. Nodes are grouped
    /// in blocks (clusters) of 16 × 16 for refreshing, regions and the hierarchy. Immutable; built from the map's metrics.
    /// </summary>
    public readonly struct NavMetrics
    {
        /// <summary>World units per node side (half a cell).</summary>
        public const int UnitsPerNode = 256;

        /// <summary>Nodes per block side.</summary>
        public const int BlockSize = 16;

        /// <summary>log2 of <see cref="BlockSize"/>.</summary>
        public const int BlockSizeShift = 4;

        /// <summary>Cost of a straight step between neighbours.</summary>
        public const int StraightCost = 10;

        /// <summary>Cost of a diagonal step between neighbours.</summary>
        public const int DiagonalCost = 14;

        // Raw coordinates (1/256 unit) to nodes: 256 units × 256 sub-units.
        private const int RawPerNodeShift = 16;

        /// <summary>Nodes per side: 128, 256 or 512.</summary>
        public readonly int NodesPerSide;

        /// <summary>log2 of <see cref="NodesPerSide"/>.</summary>
        public readonly int NodeShift;

        /// <summary><see cref="NodesPerSide"/> − 1.</summary>
        public readonly int NodeMask;

        /// <summary><see cref="NodesPerSide"/>².</summary>
        public readonly int NodeCount;

        /// <summary>Blocks per side: 8, 16 or 32.</summary>
        public readonly int BlocksPerSide;

        /// <summary>log2 of <see cref="BlocksPerSide"/>.</summary>
        public readonly int BlockShift;

        /// <summary><see cref="BlocksPerSide"/>².</summary>
        public readonly int BlockCount;

        /// <summary>The navigation geometry of a map.</summary>
        /// <exception cref="ArgumentException"><paramref name="map"/> is <c>default</c>.</exception>
        public NavMetrics(MapMetrics map)
        {
            if (!map.IsValid)
            {
                throw new ArgumentException("the map metrics were never built for a map size", nameof(map));
            }

            Map = map;
            NodesPerSide = map.CellsPerSide * 2;
            NodeShift = map.CellShift + 1;
            NodeMask = NodesPerSide - 1;
            NodeCount = NodesPerSide * NodesPerSide;
            BlocksPerSide = NodesPerSide >> BlockSizeShift;
            BlockShift = NodeShift - BlockSizeShift;
            BlockCount = BlocksPerSide * BlocksPerSide;
        }

        /// <summary>The map these nodes cover.</summary>
        public MapMetrics Map { get; }

        /// <summary>Column of a node.</summary>
        public int X(int node) => node & NodeMask;

        /// <summary>Row of a node.</summary>
        public int Z(int node) => node >> NodeShift;

        /// <summary>The node at column <paramref name="x"/>, row <paramref name="z"/>, both wrapped.</summary>
        public int Wrap(int x, int z) => (x & NodeMask) + ((z & NodeMask) << NodeShift);

        /// <summary>The node that holds <paramref name="position"/> (wrapped first).</summary>
        public int NodeOf(WorldCoord position)
        {
            WorldCoord p = Map.Wrap(position);
            return (p.RawX >> RawPerNodeShift) + ((p.RawZ >> RawPerNodeShift) << NodeShift);
        }

        /// <summary>The centre of a node.</summary>
        public WorldCoord CenterOf(int node)
        {
            const int half = 1 << (RawPerNodeShift - 1);
            return WorldCoord.FromRaw((X(node) << RawPerNodeShift) + half, (Z(node) << RawPerNodeShift) + half);
        }

        /// <summary>The cell a node lies in.</summary>
        public CellCoord CellOfNode(int node) => new CellCoord(X(node) >> 1, Z(node) >> 1);

        /// <summary>The block (cluster) of a node.</summary>
        public int BlockOf(int node) => (X(node) >> BlockSizeShift) + ((Z(node) >> BlockSizeShift) << BlockShift);

        /// <summary>The first (lowest x and z) node of a block.</summary>
        public int BlockOrigin(int block) =>
            ((block & (BlocksPerSide - 1)) << BlockSizeShift) + ((block >> BlockShift) << (BlockSizeShift + NodeShift));

        /// <summary>The block at block column <paramref name="bx"/>, row <paramref name="bz"/>, both wrapped.</summary>
        public int WrapBlock(int bx, int bz) => (bx & (BlocksPerSide - 1)) + ((bz & (BlocksPerSide - 1)) << BlockShift);

        /// <summary>Shortest signed step from <paramref name="from"/> to <paramref name="to"/> along one axis (−side/2 … side/2 − 1).</summary>
        public int Delta(int from, int to)
        {
            int d = (to - from) & NodeMask;
            return d >= (NodesPerSide >> 1) ? d - NodesPerSide : d;
        }

        /// <summary>Octile distance (10 straight, 14 diagonal) between two nodes, the shorter way round.</summary>
        public int OctileDistance(int a, int b)
        {
            int dx = Math.Abs(Delta(X(a), X(b)));
            int dz = Math.Abs(Delta(Z(a), Z(b)));
            return dx < dz ? (DiagonalCost * dx) + (StraightCost * (dz - dx)) : (DiagonalCost * dz) + (StraightCost * (dx - dz));
        }

        /// <summary>Chebyshev distance in nodes between two nodes, the shorter way round.</summary>
        public int ChebyshevDistance(int a, int b) => Math.Max(Math.Abs(Delta(X(a), X(b))), Math.Abs(Delta(Z(a), Z(b))));
    }
}
