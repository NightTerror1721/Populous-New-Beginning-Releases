using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// The square of cells an effect covers and which of them hold it (the swamp): a cell is valid unless it is open sea by its
    /// shore class (a coast cell counts as land) or scorched at the given level or more (lava being that byte on destroyed
    /// land, <see cref="LavaLand"/>). Larger squares row by row. Shared by the simulation and the view.
    /// </summary>
    public static class CoverGround
    {
        /// <summary>The scorch level from which a cell no longer holds (0x80).</summary>
        public const int DefaultScorchedLimit = 0x80;

        private static readonly sbyte[] Dx = { -1, 0, 1, 1, 1, 0, -1, -1, 0 };
        private static readonly sbyte[] Dz = { 1, 1, 1, 0, -1, -1, -1, 0, 0 };

        /// <summary>Cells of a square reaching <paramref name="size"/> cells from its centre: (2 · size + 1)².</summary>
        public static int Count(int size) => ((2 * size) + 1) * ((2 * size) + 1);

        /// <summary>The x step of cell <paramref name="i"/> of a square of <paramref name="size"/> from its centre cell.</summary>
        public static int OffsetX(int i, int size = 1) => size == 1 ? Dx[i] : (i % ((2 * size) + 1)) - size;

        /// <summary>The z step of cell <paramref name="i"/> of a square of <paramref name="size"/> from its centre cell.</summary>
        public static int OffsetZ(int i, int size = 1) => size == 1 ? Dz[i] : (i / ((2 * size) + 1)) - size;

        /// <summary>Cell <paramref name="i"/> of the square of <paramref name="size"/> round <paramref name="centre"/>.</summary>
        public static CellCoord CellAt(MapMetrics metrics, CellCoord centre, int i, int size = 1) =>
            metrics.WrapCell(centre.X + OffsetX(i, size), centre.Z + OffsetZ(i, size));

        /// <summary>
        /// True when <paramref name="cell"/> holds a cover: not open sea (when <paramref name="seaFails"/>), not scorched (or lava)
        /// at <paramref name="scorchedLimit"/> or more (0 or less: scorch never fails).
        /// </summary>
        public static bool IsValid(MapGrid map, IScorchedLandView scorched, CellCoord cell, int scorchedLimit = DefaultScorchedLimit, bool seaFails = true)
        {
            MapMetrics metrics = map.Metrics;
            CellCoord wrapped = metrics.WrapCell(cell.X, cell.Z);
            if (seaFails && ShoreShapes.ClassOf(map.Cells[wrapped].Shore) == TerrainClass.Sea)
            {
                return false;
            }

            return scorchedLimit <= 0 || scorched == null || scorched.ValueAt(wrapped) < scorchedLimit;
        }

        /// <summary>Invalid cells of the square of <paramref name="size"/> round <paramref name="centre"/>.</summary>
        public static int InvalidCount(MapGrid map, IScorchedLandView scorched, CellCoord centre, int size = 1,
            int scorchedLimit = DefaultScorchedLimit, bool seaFails = true)
        {
            int invalid = 0;
            int count = Count(size);
            for (int i = 0; i < count; i++)
            {
                invalid += IsValid(map, scorched, CellAt(map.Metrics, centre, i, size), scorchedLimit, seaFails) ? 0 : 1;
            }

            return invalid;
        }
    }
}
