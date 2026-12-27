using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The water channel in front of a coastal building (the boathouse): from each of its
    /// <see cref="FootprintCellFlags.SeaLevel"/> points, <c>length</c> points straight out along its quarter's direction (0 +z,
    /// 1 +x, 2 −z, 3 −x), each with the point beside it on either hand. It has water access when no point of it is above sea
    /// level.
    /// </summary>
    public static class WaterChannel
    {
        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepZ = { 1, 0, -1, 0 };

        /// <summary>Lanes of the channel: the line out and the line beside it on either hand.</summary>
        public const int Lanes = 3;

        /// <summary>
        /// Point <paramref name="along"/> out from <paramref name="start"/> on lane <paramref name="lane"/> (0 the line, 1 the
        /// quarter's next hand, 2 its other hand), unwrapped.
        /// </summary>
        public static CellCoord Point(CellCoord start, int quarter, int along, int lane)
        {
            int q = quarter & 3;
            int x = start.X + (StepX[q] * along);
            int z = start.Z + (StepZ[q] * along);
            if (lane != 0)
            {
                int side = lane == 1 ? (q + 1) & 3 : (q + 3) & 3;
                x += StepX[side];
                z += StepZ[side];
            }

            return new CellCoord(x, z);
        }

        /// <summary>One step of <paramref name="count"/> toward the quarter's next hand, or its other hand when <paramref name="otherHand"/>.</summary>
        public static CellCoord Beside(CellCoord start, int quarter, int count, bool otherHand)
        {
            int side = otherHand ? (quarter + 3) & 3 : (quarter + 1) & 3;
            return new CellCoord(start.X + (StepX[side] * count), start.Z + (StepZ[side] * count));
        }

        /// <summary>True when the building's channel, <paramref name="length"/> points long, is all at or below sea
        /// level.</summary>
        public static bool HasAccess(World world, in BuildingData building, int length)
        {
            BuildingStats stats = world.Definitions.Building(building.Definition);
            MapMetrics metrics = world.Map.Metrics;
            HeightLayer heights = world.Map.Heights;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            int quarter = FootprintStats.QuarterOf(building.Transform.Heading);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(quarter);
            for (int i = 0; i < cells.Length; i++)
            {
                if (!cells[i].Has(FootprintCellFlags.SeaLevel))
                {
                    continue;
                }

                var start = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                for (int along = 0; along < length; along++)
                {
                    for (int lane = 0; lane < Lanes; lane++)
                    {
                        CellCoord p = Point(start, quarter, along, lane);
                        p = metrics.WrapCell(p.X, p.Z);
                        if (heights[p.X, p.Z] > 0)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }
    }
}
