using System;
using Populous.Core.Serialization;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// A set of navigation blocks (16 × 16-node clusters) to refresh or that changed. Visited in block order, so every
    /// refresh is deterministic. One bit of state per block, allocated once; no allocation afterwards.
    /// </summary>
    public sealed class BlockRange
    {
        private readonly bool[] _marks;

        /// <summary>An empty set for a map.</summary>
        public BlockRange(in NavMetrics metrics)
        {
            Metrics = metrics;
            _marks = new bool[metrics.BlockCount];
        }

        /// <summary>The geometry the blocks belong to.</summary>
        public NavMetrics Metrics { get; }

        /// <summary>Number of blocks in the set.</summary>
        public int Count { get; private set; }

        /// <summary>True when <paramref name="block"/> is in the set.</summary>
        public bool Contains(int block) => _marks[block];

        /// <summary>Adds one block.</summary>
        public void Add(int block)
        {
            if (!_marks[block])
            {
                _marks[block] = true;
                Count++;
            }
        }

        /// <summary>Adds every block holding a node of <paramref name="cells"/> grown by <paramref name="marginNodes"/> nodes.</summary>
        public void Add(CellRegion cells, int marginNodes)
        {
            if (marginNodes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(marginNodes));
            }

            NavMetrics m = Metrics;
            int width = (cells.Width * 2) + (2 * marginNodes);
            int height = (cells.Height * 2) + (2 * marginNodes);
            if (width >= m.NodesPerSide && height >= m.NodesPerSide)
            {
                AddAll();
                return;
            }

            int x0 = (cells.Origin.X * 2) - marginNodes;
            int z0 = (cells.Origin.Z * 2) - marginNodes;
            int bx0 = x0 >> NavMetrics.BlockSizeShift;
            int bz0 = z0 >> NavMetrics.BlockSizeShift;
            int bx1 = (Math.Min(width, m.NodesPerSide) + x0 - 1) >> NavMetrics.BlockSizeShift;
            int bz1 = (Math.Min(height, m.NodesPerSide) + z0 - 1) >> NavMetrics.BlockSizeShift;
            int spanX = Math.Min(bx1 - bx0 + 1, m.BlocksPerSide);
            int spanZ = Math.Min(bz1 - bz0 + 1, m.BlocksPerSide);
            for (int dz = 0; dz < spanZ; dz++)
            {
                for (int dx = 0; dx < spanX; dx++)
                {
                    Add(m.WrapBlock(bx0 + dx, bz0 + dz));
                }
            }
        }

        /// <summary>Adds every block of the map.</summary>
        public void AddAll()
        {
            Array.Fill(_marks, true);
            Count = _marks.Length;
        }

        /// <summary>Adds every block of <paramref name="other"/>.</summary>
        public void Add(BlockRange other)
        {
            for (int b = other.Next(-1); b >= 0; b = other.Next(b))
            {
                Add(b);
            }
        }

        /// <summary>Adds every block of <paramref name="other"/> and its eight neighbours (wrapped).</summary>
        public void AddGrown(BlockRange other)
        {
            for (int b = other.Next(-1); b >= 0; b = other.Next(b))
            {
                AddWithNeighbours(b);
            }
        }

        /// <summary>Adds <paramref name="block"/> and its eight neighbours (wrapped).</summary>
        public void AddWithNeighbours(int block)
        {
            NavMetrics m = Metrics;
            int bx = block & (m.BlocksPerSide - 1);
            int bz = block >> m.BlockShift;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    Add(m.WrapBlock(bx + dx, bz + dz));
                }
            }
        }

        /// <summary>Empties the set.</summary>
        public void Clear()
        {
            if (Count != 0)
            {
                Array.Clear(_marks, 0, _marks.Length);
                Count = 0;
            }
        }

        /// <summary>The first block in the set after <paramref name="block"/> (−1 to start), or −1 when there is none.</summary>
        public int Next(int block)
        {
            for (int b = block + 1; b < _marks.Length; b++)
            {
                if (_marks[b])
                {
                    return b;
                }
            }

            return -1;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_marks);
            // not saved, fixed at build: Metrics
            writer.Add(Count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_marks.AsSpan());
            Count = reader.ReadInt();
        }
    }
}
