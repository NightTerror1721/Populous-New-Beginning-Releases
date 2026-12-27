using System;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// The 8 × 8-cell blocks of a map that hold a change (plan F18.1 P3): unlike a <see cref="CellRegion"/>, changes far
    /// apart stay apart, so a refresh can skip the land between them. A block is the same area as a navigation block
    /// (16 × 16 nodes). Kept as marks plus a list (insertion order); no allocation after construction.
    /// </summary>
    public sealed class CellBlockSet
    {
        /// <summary>Cells per block side.</summary>
        public const int BlockCells = 8;

        /// <summary>log2 of <see cref="BlockCells"/>.</summary>
        public const int BlockCellsShift = 3;

        private readonly bool[] _marks;
        private readonly int[] _blocks;

        /// <summary>An empty set for a map.</summary>
        public CellBlockSet(in MapMetrics metrics)
        {
            Metrics = metrics;
            BlocksPerSide = metrics.CellsPerSide >> BlockCellsShift;
            BlockShift = metrics.CellShift - BlockCellsShift;
            _marks = new bool[BlocksPerSide * BlocksPerSide];
            _blocks = new int[_marks.Length];
        }

        /// <summary>The map the blocks belong to.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>Blocks per map side.</summary>
        public int BlocksPerSide { get; }

        /// <summary>log2 of <see cref="BlocksPerSide"/>.</summary>
        public int BlockShift { get; }

        /// <summary>Blocks in the set.</summary>
        public int Count { get; private set; }

        /// <summary>Block <paramref name="index"/> of the set (0 … <see cref="Count"/> − 1, in the order they were added).</summary>
        public int this[int index] => _blocks[index];

        /// <summary>True when <paramref name="block"/> is in the set.</summary>
        public bool Contains(int block) => _marks[block];

        /// <summary>The block holding cell (<paramref name="x"/>, <paramref name="z"/>), wrapped.</summary>
        public int BlockOf(int x, int z) =>
            ((x & Metrics.CellMask) >> BlockCellsShift) + (((z & Metrics.CellMask) >> BlockCellsShift) << BlockShift);

        /// <summary>Adds the block holding cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public void Add(int x, int z) => AddBlock(BlockOf(x, z));

        /// <summary>Adds one block.</summary>
        public void AddBlock(int block)
        {
            if (!_marks[block])
            {
                _marks[block] = true;
                _blocks[Count++] = block;
            }
        }

        /// <summary>Adds every block of <paramref name="other"/>.</summary>
        public void Add(CellBlockSet other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            for (int i = 0; i < other.Count; i++)
            {
                AddBlock(other._blocks[i]);
            }
        }

        /// <summary>Empties the set.</summary>
        public void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                _marks[_blocks[i]] = false;
            }

            Count = 0;
        }

        /// <summary>Writes the blocks in the order they were added (plan F17.3).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(Count);
            for (int i = 0; i < Count; i++)
            {
                writer.Add(_blocks[i]);
            }
        }

        /// <summary>Replaces the set with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Clear();
            int count = reader.ReadCount(_blocks.Length);
            for (int i = 0; i < count; i++)
            {
                int block = reader.ReadInt();
                if ((uint)block >= (uint)_marks.Length)
                {
                    throw new StateFormatException("block " + block + " outside the map");
                }

                AddBlock(block);
            }
        }
    }
}
