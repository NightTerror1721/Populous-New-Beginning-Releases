using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// The 1.5's pray positions in front of a worship site: rows of <see cref="WorshipSiteDefinition.FirstRow"/>, +
    /// <see cref="WorshipSiteDefinition.RowGrowth"/>… positions at <see cref="WorshipSiteDefinition.FirstRadius"/> +
    /// <see cref="WorshipSiteDefinition.RowStep"/> · k units from the site's cell centre, in front of it: the 1.5 stores each
    /// one at −radius along its angle (z −= r·cos); in a row the positions go 0, −s, +s, −2s, +2s… with s = spread / (n − 1),
    /// around the site's heading. Cut at <see cref="WorshipSiteDefinition.Slots"/>. The 1.5 turns the rows by quarters only,
    /// rounded down (in the original: heading / 512), which is the same in every original level; here a site that faces any way
    /// has its people in front too.
    /// </summary>
    public static class PrayPositions
    {
        /// <summary>
        /// Position <paramref name="slot"/> (0 … slots − 1) of a site whose cell centre is <paramref name="centre"/> and whose
        /// heading is <paramref name="heading"/>.
        /// </summary>
        public static WorldCoord Of(WorshipSiteDefinition site, WorldCoord centre, Angle heading, int slot, MapMetrics metrics)
        {
            int row = 0;
            int first = 0;
            int count = System.Math.Max(1, site.FirstRow);
            while (slot >= first + count)
            {
                first += count;
                row++;
                count = System.Math.Max(1, site.FirstRow + (site.RowGrowth * row));
            }

            int index = slot - first;
            int step = count > 1 ? site.Spread / (count - 1) : 0;
            int side = index % 2 == 1 ? -1 : 1;
            int offset = index == 0 ? 0 : ((index + 1) / 2) * step * side;
            Angle angle = heading + offset;
            int radius = site.FirstRadius + (site.RowStep * row);
            long x = ((long)radius * angle.Sin().Raw) >> 16;
            long z = ((long)radius * angle.Cos().Raw) >> 16;
            return metrics.Wrap(WorldCoord.FromUnits(centre.UnitsX - (int)x, centre.UnitsZ - (int)z));
        }
    }
}
