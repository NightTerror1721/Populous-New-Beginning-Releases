using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// What a building spot loses to its ground: uneven ground (height spread over the footprint and a one-cell margin,
    /// whatever the altitude) and, except for towers (garrison), a narrow passage (sea, cliffs or a valley closer than
    /// <c>narrowCells</c> on both sides). A penalty, never a ban: the best of what is left is still built when nothing flat and
    /// open remains. About (2r+3)² height reads plus <see cref="PassageWidth"/>; no allocation.
    /// </summary>
    public static class SpotQuality
    {
        /// <summary>Penalty of any narrow spot: it loses to every open one nearby whatever its distance or risk.</summary>
        public const int NarrowPenalty = 3000;

        /// <summary>Extra penalty per cell the passage is narrower than <c>narrowCells</c>.</summary>
        public const int NarrowPerCell = 300;

        /// <summary>Height spread that still counts as flat (a ring search stops at the first such open spot).</summary>
        public const int GoodSpread = 160;

        /// <summary>Most the unevenness can cost.</summary>
        public const int MaxUnevenPenalty = 2400;

        /// <summary>
        /// The penalty of <paramref name="building"/> at <paramref name="anchor"/>: height spread × <paramref name="unevenWeight"/>
        /// (capped) plus the narrow passage penalty; 0 = flat and open.
        /// </summary>
        public static int Penalty(IWorldView view, NavGrid land, int building, CellCoord anchor, int narrowCells, int unevenWeight)
        {
            ref readonly BuildingStats stats = ref view.Definitions.Building(DefinitionIndex.FromInt(building));
            int radius = stats.Footprint.RadiusCells(0);
            int penalty = Math.Min(MaxUnevenPenalty, HeightSpread(view.Map.Heights, anchor, radius) * unevenWeight);
            if (narrowCells > 0 && !stats.Has(BuildingRoles.Garrison))
            {
                // At the anchor only: the width across already includes the footprint (sampling its edges too marks most of a
                // hill base narrow and pushed huts onto real passages in campaign 7).
                MapMetrics metrics = view.Map.Metrics;
                int width = PassageWidth.Cells(land, metrics.CellCenter(metrics.WrapCell(anchor.X, anchor.Z)), narrowCells);
                if (width < narrowCells)
                {
                    penalty += NarrowPenalty + ((narrowCells - width) * NarrowPerCell);
                }
            }

            return penalty;
        }

        /// <summary>Height spread up to which a sample counts as buildable room (a hill side, not a cliff); flatter counts more.</summary>
        public const int RoomSpread = 600;

        /// <summary>Cells between room samples.</summary>
        public const int RoomStep = 3;

        /// <summary>
        /// Buildable room round <paramref name="centre"/> (an expansion tower's spot): samples every <see cref="RoomStep"/>
        /// cells within <paramref name="reach"/> on open land with no building, plan, blocking scenery or reincarnation site
        /// area whose ground (a footprint of <paramref name="radius"/>) spreads at most <see cref="RoomSpread"/>; 1000 per
        /// sample plus how flat it is (RoomSpread − spread), so flat land wins on any hill. At most (2·reach/RoomStep+1)²
        /// samples.
        /// </summary>
        public static int BuildableRoom(IWorldView view, NavGrid land, CellCoord centre, int reach, int radius)
        {
            if (land == null)
            {
                return 0;
            }

            MapMetrics metrics = view.Map.Metrics;
            NavMetrics nav = land.Metrics;
            int room = 0;
            int steps = reach / RoomStep;
            for (int sz = -steps; sz <= steps; sz++)
            {
                for (int sx = -steps; sx <= steps; sx++)
                {
                    if ((sx * sx) + (sz * sz) > steps * steps)
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(centre.X + (sx * RoomStep), centre.Z + (sz * RoomStep));
                    int node = nav.NodeOf(metrics.CellCenter(cell));
                    if (!PassageWidth.IsOpen(land, node) || (land.FlagsOf(node) & (NavNodeFlags.Structure | NavNodeFlags.Obstacle)) != 0
                        || view.Footprints[cell].Building != 0 || !view.Footprints[cell].SiteOwner.IsNeutral)
                    {
                        continue; // not land, a building or plan, or a reincarnation site's area (nothing is built there)
                    }

                    int spread = HeightSpread(view.Map.Heights, cell, radius);
                    if (spread <= RoomSpread)
                    {
                        room += 1000 + RoomSpread - spread;
                    }
                }
            }

            return room;
        }

        /// <summary>True when <paramref name="penalty"/> is flat and open enough to take without looking further.</summary>
        public static bool IsGood(int penalty, int unevenWeight) => penalty <= GoodSpread * unevenWeight;

        /// <summary>Highest minus lowest height point within <paramref name="radius"/> cells of <paramref name="anchor"/>, plus a margin cell.</summary>
        public static int HeightSpread(HeightLayer heights, CellCoord anchor, int radius)
        {
            int mask = heights.Metrics.CellMask;
            int reach = Math.Max(1, radius) + 1;
            int low = int.MaxValue;
            int high = int.MinValue;
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int h = heights[(anchor.X + dx) & mask, (anchor.Z + dz) & mask];
                    low = Math.Min(low, h);
                    high = Math.Max(high, h);
                }
            }

            return high - low;
        }
    }
}
