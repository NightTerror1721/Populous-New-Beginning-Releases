using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Whether a point is land for people: a land cell is land, an open-sea cell is not, and a coast cell is land where its
    /// shape's 8 × 8 mask of 64-unit sub-cells says so (bytes 6 … 13 = rows from the cell's far z edge, bit 7 = the near x
    /// edge). The height of the point plays no part: people stand on the land strip of a coast cell even where the ground is at
    /// sea level.
    /// </summary>
    public static class ShoreLand
    {
        // our 4-bit land mask → the original's shape code.
        private static readonly byte[] ShapeFromMask = { 1, 8, 9, 5, 6, 14, 2, 11, 7, 4, 15, 10, 3, 13, 12, 0 };

        // Per shape code: class (1 land, 2 sea, else coast), then the 8 mask rows.
        private static readonly byte[] Class = { 0x01, 0x02, 0x04, 0x04, 0x04, 0x04, 0x08, 0x08, 0x08, 0x08, 0x10, 0x10, 0x10, 0x10, 0x20, 0x20 };

        private static readonly byte[] Rows =
        {
            0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xff, 0xff, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff,
            0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0,
            0x03, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03, 0x03,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xc0, 0xc0,
            0xc0, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xff, 0xff,
            0xff, 0xff, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0, 0xc0,
            0xff, 0xff, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
            0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0xff, 0xff,
            0x03, 0x03, 0x03, 0x03, 0x03, 0x03, 0xc0, 0xc0,
            0xc0, 0xc0, 0x03, 0x03, 0x03, 0x03, 0x03, 0x03,
        };

        /// <summary>One cell, the distance a coast route end is moved inland (in the original: 0x200).</summary>
        public const int InlandShiftUnits = 0x200;

        /// <summary>
        /// A route end for a person: on a coast cell the point moves <see cref="InlandShiftUnits"/> away from the sea (the
        /// cell's shore direction, plus half a turn); elsewhere it stays. The planner never routes through coast cells.
        /// </summary>
        public static WorldCoord ShiftInland(MapGrid map, WorldCoord point)
        {
            MapMetrics metrics = map.Metrics;
            WorldCoord p = metrics.Wrap(point);
            CellCoord cell = metrics.CellOf(p);
            if (ShoreShapes.ClassOf(map.Cells[cell].Shore) != TerrainClass.Coast)
            {
                return p;
            }

            Core.Mathematics.Angle sea = Movement.Arrival.ShoreDirection(map, cell, Core.Mathematics.Angle.Zero);
            Core.Mathematics.Angle inland = sea + Core.Mathematics.Angle.HalfTurn;
            long reach = (long)InlandShiftUnits << WorldCoord.SubUnitBits;
            return metrics.Wrap(p + WorldOffset.FromRaw((int)((inland.Sin().Raw * reach) >> 16), (int)((inland.Cos().Raw * reach) >> 16)));
        }

        /// <summary>True when <paramref name="point"/> is land for a person.</summary>
        public static bool IsLandAt(MapGrid map, WorldCoord point)
        {
            MapMetrics metrics = map.Metrics;
            WorldCoord p = metrics.Wrap(point);
            CellCoord cell = metrics.CellOf(p);
            int code = ShapeFromMask[(int)map.Cells[cell].Shore & 0xF];
            byte kind = Class[code];
            if ((kind & 0x01) != 0)
            {
                return true;
            }

            if ((kind & 0x3C) == 0)
            {
                return false;
            }

            int x = (p.RawX >> WorldCoord.SubUnitBits) & (MapMetrics.UnitsPerCell - 1);
            int z = (p.RawZ >> WorldCoord.SubUnitBits) & (MapMetrics.UnitsPerCell - 1);
            int row = (0xFF - (z >> 1)) >> 5;
            int bit = 7 - (x >> 6);
            return (Rows[(code * 8) + row] & (1 << bit)) != 0;
        }

        /// <summary>True when <paramref name="point"/> is on a coast cell (shape class bits 0x3C).</summary>
        public static bool IsCoastAt(MapGrid map, WorldCoord point)
        {
            CellCoord cell = map.Metrics.CellOf(map.Metrics.Wrap(point));
            return (Class[ShapeFromMask[(int)map.Cells[cell].Shore & 0xF]] & 0x3C) != 0;
        }
    }
}
