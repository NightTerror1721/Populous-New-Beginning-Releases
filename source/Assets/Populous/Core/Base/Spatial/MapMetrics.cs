using System;
using Populous.Core.Mathematics;

namespace Populous.Core.Spatial
{
    /// <summary>
    /// Everything that depends on the map size: masks, shifts and the geometry of the wrapping (toroidal) world.
    /// The map is a square of 64, 128, 256 or 512 cells that wraps at its edges, so every axis is a circle and the
    /// distance between two points goes "the short way round". Because the sizes are powers of two, wrapping is a
    /// single AND with a mask. Immutable; built once per level and passed by <c>in</c> to whoever needs it.
    /// Always build it with the constructor: <c>default(MapMetrics)</c> has every mask at 0 and answers nonsense
    /// (see <see cref="IsValid"/>).
    /// </summary>
    public readonly struct MapMetrics
    {
        /// <summary>World units per cell side (confirmed in the original's constants).</summary>
        public const int UnitsPerCell = 512;

        /// <summary>log2 of <see cref="UnitsPerCell"/>.</summary>
        public const int UnitsPerCellShift = 9;

        /// <summary>Shift from sub-units to cells (9 + 8 = 17).</summary>
        public const int SubUnitsPerCellShift = UnitsPerCellShift + WorldCoord.SubUnitBits;

        /// <summary>The size this was built for.</summary>
        public readonly MapSize Size;

        /// <summary>Cells per side: 64, 128, 256 or 512.</summary>
        public readonly int CellsPerSide;

        /// <summary>log2 of <see cref="CellsPerSide"/>: 6 … 9.</summary>
        public readonly int CellShift;

        /// <summary><see cref="CellsPerSide"/> − 1.</summary>
        public readonly int CellMask;

        /// <summary>Number of cells: <see cref="CellsPerSide"/>².</summary>
        public readonly int CellCount;

        /// <summary>World side in units: 32,768 … 262,144.</summary>
        public readonly int WorldUnits;

        /// <summary>World side in sub-units: 2^23 … 2^26 (an int holds a coordinate plus a whole world of offset).</summary>
        public readonly int WorldRawSize;

        /// <summary><see cref="WorldRawSize"/> − 1: the wrapping mask for coordinates.</summary>
        public readonly int WorldRawMask;

        /// <summary>
        /// Derives every field from <paramref name="size"/>. A value that is not a <see cref="MapSize"/> throws
        /// <see cref="ArgumentOutOfRangeException"/> (a data error found when the level loads).
        /// </summary>
        public MapMetrics(MapSize size)
        {
            if (!IsSupported((int)size))
            {
                throw new ArgumentOutOfRangeException(nameof(size), (int)size, "The map size must be 64, 128, 256 or 512 cells.");
            }

            Size = size;
            CellsPerSide = (int)size;
            CellShift = IntMath.Log2((uint)CellsPerSide);
            CellMask = CellsPerSide - 1;
            CellCount = CellsPerSide * CellsPerSide;
            WorldUnits = CellsPerSide << UnitsPerCellShift;
            WorldRawSize = WorldUnits << WorldCoord.SubUnitBits;
            WorldRawMask = WorldRawSize - 1;
        }

        /// <summary>True for a side (cells) that is a <see cref="MapSize"/>: 64, 128, 256 or 512.</summary>
        public static bool IsSupported(int cellsPerSide) =>
            cellsPerSide == (int)MapSize.Small || cellsPerSide == (int)MapSize.Medium || cellsPerSide == (int)MapSize.Large
            || cellsPerSide == (int)MapSize.Huge;

        /// <summary>False for <c>default(MapMetrics)</c>, which was never built for a map size.</summary>
        public bool IsValid => CellsPerSide != 0;

        /// <summary>The same point brought into [0, <see cref="WorldRawSize"/>) on both axes.</summary>
        public WorldCoord Wrap(WorldCoord position) =>
            WorldCoord.FromRaw(position.RawX & WorldRawMask, position.RawZ & WorldRawMask);

        /// <summary>
        /// Shortest displacement from <paramref name="from"/> to <paramref name="to"/> on the torus. Each component is in
        /// [−<see cref="WorldRawSize"/>/2, <see cref="WorldRawSize"/>/2): exactly half a world away counts as negative.
        /// </summary>
        public WorldOffset Offset(WorldCoord from, WorldCoord to) =>
            WorldOffset.FromRaw(ShortestDelta(from.RawX, to.RawX), ShortestDelta(from.RawZ, to.RawZ));

        /// <summary>
        /// The original's map distance: both positions in steps of 256 units (half cells), each axis wrapped, squared and
        /// summed. With <paramref name="wholeCells"/> the steps are taken down to even ones first (its callers' <c>&amp;
        /// 0xfe</c>).
        /// </summary>
        public int HalfCellDistanceSquared(WorldCoord a, WorldCoord b, bool wholeCells = false)
        {
            int steps = WorldUnits >> 8;
            int keep = wholeCells ? ~1 : ~0;
            int dx = HalfCellDelta((a.RawX >> (WorldCoord.SubUnitBits + 8)) & keep, (b.RawX >> (WorldCoord.SubUnitBits + 8)) & keep, steps);
            int dz = HalfCellDelta((a.RawZ >> (WorldCoord.SubUnitBits + 8)) & keep, (b.RawZ >> (WorldCoord.SubUnitBits + 8)) & keep, steps);
            return (dx * dx) + (dz * dz);
        }

        private static int HalfCellDelta(int a, int b, int steps)
        {
            int d = Math.Abs(a - b) % steps;
            return d > steps / 2 ? steps - d : d;
        }

        /// <summary>Squared wrapped distance in sub-units² (at most 2^51, on a 512 map).</summary>
        public long DistanceSquaredRaw(WorldCoord a, WorldCoord b)
        {
            long dx = ShortestDelta(a.RawX, b.RawX);
            long dz = ShortestDelta(a.RawZ, b.RawZ);
            return dx * dx + dz * dz;
        }

        /// <summary>Wrapped Euclidean distance in whole world units, rounded down.</summary>
        public int DistanceUnits(WorldCoord a, WorldCoord b) =>
            (int)(IntMath.Sqrt((ulong)DistanceSquaredRaw(a, b)) >> WorldCoord.SubUnitBits);

        /// <summary>
        /// True when the wrapped distance is at most <paramref name="radiusUnits"/> world units. Compares squares: no
        /// square root. A negative radius is never satisfied.
        /// </summary>
        public bool IsWithinUnits(WorldCoord a, WorldCoord b, int radiusUnits)
        {
            if (radiusUnits < 0)
            {
                return false;
            }
            if (radiusUnits >= WorldUnits)
            {
                // No wrapped distance exceeds half the diagonal (< WorldUnits), and squaring a huge radius would overflow.
                return true;
            }
            long radiusRaw = (long)radiusUnits << WorldCoord.SubUnitBits;
            return DistanceSquaredRaw(a, b) <= radiusRaw * radiusRaw;
        }

        /// <summary>The cell that contains <paramref name="position"/> (wrapped first).</summary>
        public CellCoord CellOf(WorldCoord position) => new CellCoord(
            (position.RawX & WorldRawMask) >> SubUnitsPerCellShift,
            (position.RawZ & WorldRawMask) >> SubUnitsPerCellShift);

        /// <summary>Cell coordinates brought into [0, <see cref="CellsPerSide"/>).</summary>
        public CellCoord WrapCell(int x, int z) => new CellCoord(x & CellMask, z & CellMask);

        /// <summary>Row-major index of a cell (wrapped first): x + z × <see cref="CellsPerSide"/>.</summary>
        public int CellIndex(CellCoord cell) => (cell.X & CellMask) + ((cell.Z & CellMask) << CellShift);

        /// <summary>The cell of a row-major index (wrapped into [0, <see cref="CellCount"/>)).</summary>
        public CellCoord CellAt(int cellIndex) => new CellCoord(cellIndex & CellMask, (cellIndex >> CellShift) & CellMask);

        /// <summary>The centre point of a cell (wrapped first).</summary>
        public WorldCoord CellCenter(CellCoord cell)
        {
            const int halfCellRaw = 1 << (SubUnitsPerCellShift - 1);
            return WorldCoord.FromRaw(
                ((cell.X & CellMask) << SubUnitsPerCellShift) + halfCellRaw,
                ((cell.Z & CellMask) << SubUnitsPerCellShift) + halfCellRaw);
        }

        // (to − from) on a circle of WorldRawSize, as the shortest signed step: wrap into [0, size), then move the
        // upper half to the negative side.
        private int ShortestDelta(int from, int to)
        {
            int delta = unchecked(to - from) & WorldRawMask;
            return delta >= (WorldRawSize >> 1) ? delta - WorldRawSize : delta;
        }
    }
}
