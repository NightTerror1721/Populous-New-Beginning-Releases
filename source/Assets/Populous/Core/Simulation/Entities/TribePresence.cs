using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Which tribes have people (or buildings) in each block of <see cref="BlockCells"/> × <see cref="BlockCells"/> cells (plan F18.1 P0.5):
    /// one bit per playable tribe (raw − 1; neutral people set none). Enemy scans skip the cells of blocks that hold no
    /// enemy of the scanner. The mask is a superset: every person in the units index has its bit in its block (a move,
    /// a placement, a conversion or a return from a building sets it), and bits of people who left are only cleared by
    /// <see cref="Rebuild"/> (once a tick). A skipped cell therefore holds no enemy, so scans find what a full scan finds.
    /// No allocation after construction.
    /// </summary>
    public sealed class TribePresence
    {
        /// <summary>log2 of the block side in cells.</summary>
        public const int BlockShift = 3;

        /// <summary>Block side in cells.</summary>
        public const int BlockCells = 1 << BlockShift;

        private readonly byte[] _masks;
        private readonly int _cellShift;
        private readonly int _cellMask;
        private readonly int _blockRowShift;

        /// <summary>Blocks for the map of <paramref name="metrics"/>.</summary>
        public TribePresence(MapMetrics metrics)
        {
            if (TribeId.MaxTribes > 8)
            {
                throw new InvalidOperationException("one byte holds the presence of 8 tribes at most");
            }

            if (metrics.CellsPerSide < BlockCells || (metrics.CellsPerSide & (BlockCells - 1)) != 0)
            {
                throw new ArgumentException("the map side must be a multiple of " + BlockCells + " cells", nameof(metrics));
            }

            _cellShift = metrics.CellShift;
            _cellMask = metrics.CellMask;
            _blockRowShift = _cellShift - BlockShift;
            BlocksPerSide = metrics.CellsPerSide >> BlockShift;
            _masks = new byte[BlocksPerSide * BlocksPerSide];
        }

        /// <summary>Blocks along a side.</summary>
        public int BlocksPerSide { get; }

        /// <summary>The bit of <paramref name="tribe"/>; 0 for neutral.</summary>
        public static byte BitOf(TribeId tribe) => tribe.IsNeutral ? (byte)0 : (byte)(1 << (tribe.Raw - 1));

        /// <summary>The block of cell index <paramref name="cellIndex"/> (<see cref="MapMetrics.CellIndex"/>).</summary>
        public int BlockOfCell(int cellIndex) =>
            ((cellIndex & _cellMask) >> BlockShift) + (((cellIndex >> _cellShift) >> BlockShift) << _blockRowShift);

        /// <summary>The tribes that may have people on cell <paramref name="cellIndex"/> (a superset).</summary>
        public byte MaskAtCell(int cellIndex) => _masks[BlockOfCell(cellIndex)];

        /// <summary>A person of <paramref name="owner"/> is now on cell <paramref name="cellIndex"/>.</summary>
        public void Mark(int cellIndex, TribeId owner)
        {
            if (!owner.IsNeutral)
            {
                _masks[BlockOfCell(cellIndex)] |= (byte)(1 << (owner.Raw - 1));
            }
        }

        /// <summary>Clears every block (a rebuild follows: <see cref="Mark"/> for everything indexed).</summary>
        public void Clear() => Array.Clear(_masks, 0, _masks.Length);

        /// <summary>Writes the masks (plan F17.3).</summary>
        internal void WriteState(Populous.Core.Serialization.StateWriter writer) => writer.AddBytes(_masks);

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(Populous.Core.Serialization.StateReader reader)
        {
            ReadOnlySpan<byte> masks = reader.ReadBytes(_masks.Length);
            if (masks.Length != _masks.Length)
            {
                throw new Populous.Core.Serialization.StateFormatException("tribe presence of " + masks.Length + " blocks, the map has " + _masks.Length);
            }

            masks.CopyTo(_masks);
        }

        /// <summary>
        /// Cells from wrapped column <paramref name="cellX"/> to the last column of its block, at most
        /// <paramref name="limit"/>: how far a row scan may jump past a block with no bit it wants.
        /// </summary>
        public static int RestOfBlock(int cellX, int limit) => Math.Min(BlockCells - 1 - (cellX & (BlockCells - 1)), limit);
    }
}
