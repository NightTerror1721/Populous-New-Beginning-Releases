using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    // Towers that defend: a fire warrior's range grows 10 % per height band (altitude / 128), yet towers took the flattest spot
    // within 6 cells of their site and any tower within 10 cells (mostly an expansion tower) counted as the site's. Now an
    // approach or watch tower takes the highest legal spot within TowerCoverCells of its site (less uneven, then nearer, on a
    // tie) and only a tower that close covers the site.
    public sealed partial class ConstructionModule
    {
        /// <summary>Cells round a tower site within which a tower is placed for it and covers it.</summary>
        public const int TowerCoverCells = 4;

        private const int BandScore = 1000;
        private const int HighCellCost = 40;

        private bool _highSite; // the wished building goes on the highest spot near _site (TryHighRing)

        // The watch tower cell when the base has one and no own tower (any phase) or tower plan covers it.
        private bool TryWatchTower(in AiContext context, BaseLayout layout, out CellCoord site)
        {
            site = layout.WatchTower;
            return layout.HasWatchTower && !HasGarrisonNear(context, site, TowerCoverCells) && !IsPlacingNear(context, site, TowerCoverCells);
        }

        // The legal anchor within `radius` cells (a disc) of `middle` on the highest band; less uneven, then nearer, on a tie.
        private bool TryHighRing(in AiContext context, BaseLayout layout, int building, CellCoord middle, int radius, out CellCoord anchor, out int quarter)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            AiMapParameters ids = context.Ai.MapParameters;
            int narrow = context.Parameters.Get(ids.NarrowCells);
            int uneven = context.Parameters.Get(ids.UnevenWeight);
            NavGrid land = MapFacts.LandLayer(context.View)?.Grid;
            long best = long.MinValue;
            anchor = default;
            quarter = 0;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int d2 = (dx * dx) + (dz * dz);
                    if (d2 > radius * radius)
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(middle.X + dx, middle.Z + dz);
                    if (IsBad(cell, context.Tick) || IsPlacing(context, cell) || !TryQuarter(context, layout, building, cell, out int q))
                    {
                        continue;
                    }

                    long score = ((long)(context.View.Map.Heights[cell.X, cell.Z] >> 7) * BandScore)
                        - SpotQuality.Penalty(context.View, land, building, cell, narrow, uneven) - ((long)d2 * HighCellCost);
                    if (score > best)
                    {
                        best = score;
                        anchor = cell;
                        quarter = q;
                    }
                }
            }

            return best != long.MinValue;
        }
    }
}
