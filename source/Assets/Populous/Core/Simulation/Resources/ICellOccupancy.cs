using Populous.Core.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Whether something stands on a cell that keeps a regrowing tree off it (plan F8, D27; the original's cell flags
    /// 0x10606: building, no-access, plan footprint). F8: buildings (<see cref="BuildingCellOccupancy"/>); F9 adds plans.
    /// </summary>
    public interface ICellOccupancy
    {
        /// <summary>True when <paramref name="cell"/> is taken.</summary>
        bool IsOccupied(CellCoord cell);
    }
}
