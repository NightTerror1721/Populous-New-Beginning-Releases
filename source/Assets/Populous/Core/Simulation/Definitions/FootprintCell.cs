using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Definitions
{
    /// <summary>One cell of a turned footprint: its offset from the anchor cell and its flags (plan F9.2).</summary>
    public readonly struct FootprintCell
    {
        /// <summary>A cell.</summary>
        public FootprintCell(CellCoord offset, FootprintCellFlags flags)
        {
            Offset = offset;
            Flags = flags;
        }

        /// <summary>Cells from the anchor (the building's cell).</summary>
        public readonly CellCoord Offset;

        /// <summary>What the cell is; <see cref="FootprintCellFlags.Level"/> and <see cref="FootprintCellFlags.SeaLevel"/> are about its first corner point.</summary>
        public readonly FootprintCellFlags Flags;

        /// <summary>True when every flag of <paramref name="flags"/> is set.</summary>
        public bool Has(FootprintCellFlags flags) => (Flags & flags) == flags;
    }
}
