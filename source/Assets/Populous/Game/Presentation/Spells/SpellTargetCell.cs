using System;
using Populous.Core.Spatial;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// The outline of the cell a cast lands on. A shaman's spell starts at the centre of the cell of the clicked point, up to
    /// half a cell away from the pointer: the outline shows which one. Ours, the original marks nothing. No engine types.
    /// </summary>
    public static class SpellTargetCell
    {
        /// <summary>Points along one side, so the outline follows the ground's swell and the cell's own corners.</summary>
        public const int PointsPerSide = 4;

        /// <summary>Points of the closed outline.</summary>
        public const int Points = PointsPerSide * 4;

        /// <summary>
        /// Point <paramref name="index"/> of the outline of <paramref name="cell"/> in world units, clockwise from its first
        /// corner; not wrapped (a point on the far side may be one cell past the map's edge).
        /// </summary>
        public static (int X, int Z) Outline(CellCoord cell, int index)
        {
            if ((uint)index >= Points)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            const int side = MapMetrics.UnitsPerCell;
            int along = index % PointsPerSide * side / PointsPerSide;
            int x = cell.X * side, z = cell.Z * side;
            switch (index / PointsPerSide)
            {
                case 0: return (x, z + along);
                case 1: return (x + along, z + side);
                case 2: return (x + side, z + side - along);
                default: return (x + side - along, z);
            }
        }
    }
}
