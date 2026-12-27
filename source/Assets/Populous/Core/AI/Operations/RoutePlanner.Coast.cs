using System;
using Populous.AI.MapAnalysis;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The way by sea to a target on the tribe's own land (AI study 2026-12-26: the sea is the shorter way on every map with a way
    /// on foot). The map facts keep some two dozen shore points a coast, often none near either base, so the shore is read here
    /// cell by cell round both.
    /// </summary>
    public static partial class RoutePlanner
    {
        /// <summary>Cells round the start a quay is looked for in.</summary>
        public const int QuayCells = 40;

        /// <summary>Cells round the target a landing is looked for in.</summary>
        public const int LandingCells = 28;

        /// <summary>Seas kept apart round the start.</summary>
        private const int MaxSeas = 8;

        /// <summary>Cells from the shore a boat's water may be.</summary>
        private const int ShoreCells = 2;

        /// <summary>
        /// The shore by <paramref name="to"/> with the least walk, sail and walk from <paramref name="from"/> on the same land mass (one
        /// a known tower of <paramref name="target"/> reaches only when there is no other), and the shore to board at. False on two land
        /// masses, or with no sea that touches both.
        /// </summary>
        public static bool TryCoast(in AiContext context, WorldCoord from, WorldCoord to, TribeId target, out WorldCoord quay, out WorldCoord landing) =>
            TryCoast(context, from, to, target, out quay, out landing, out _);

        // As above, with what it takes in ticks.
        private static bool TryCoast(in AiContext context, WorldCoord from, WorldCoord to, TribeId target, out WorldCoord quay, out WorldCoord landing, out long ticks)
        {
            ticks = 0;
            quay = default;
            landing = default;
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            NavLayer water = MapFacts.WaterLayer(view);
            NavLayer land = MapFacts.LandLayer(view);
            if (water == null || land == null || !context.Map.Reachable(view, from, to, MoveDomain.Foot))
            {
                return false;
            }

            int start = land.NearestUsable(land.Grid.Metrics.NodeOf(from), ShoreCells * 2);
            if (start < 0)
            {
                return false;
            }

            int home = land.Regions.RegionOf(start);
            int direct = metrics.DistanceUnits(from, to);
            Span<Quay> quays = stackalloc Quay[MaxSeas];
            int seas = FindQuays(metrics, land, water, metrics.CellOf(from), home, Math.Min(QuayCells, direct / 2 / MapMetrics.UnitsPerCell), quays);
            if (seas == 0)
            {
                return false;
            }

            long best = long.MaxValue;
            int reach = Math.Min(LandingCells, direct / 2 / MapMetrics.UnitsPerCell);
            CellCoord middle = metrics.CellOf(to);
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if ((dx * dx) + (dz * dz) > reach * reach
                        || !Shore(metrics, land, water, metrics.WrapCell(middle.X + dx, middle.Z + dz), home, out int dry, out int wet, out int sea))
                    {
                        continue;
                    }

                    int k = QuayOn(quays, seas, sea);
                    if (k == seas)
                    {
                        continue;
                    }

                    WorldCoord ground = land.Grid.Metrics.CenterOf(dry);
                    WorldCoord board = land.Grid.Metrics.CenterOf(quays[k].Land);
                    long sail = (long)metrics.DistanceUnits(water.Grid.Metrics.CenterOf(quays[k].Water), water.Grid.Metrics.CenterOf(wet))
                        * VehicleTicksPerCell / MapMetrics.UnitsPerCell;
                    long time = Walk(metrics, from, board) + sail + Walk(metrics, ground, to);
                    if (time < best && EnemyForce.InTowerReach(context, target, ground))
                    {
                        time *= 2;
                    }

                    if (time < best)
                    {
                        best = time;
                        quay = board;
                        landing = ground;
                    }
                }
            }

            ticks = context.Clock.Ticks(best);
            return best != long.MaxValue;
        }

        /// <summary>The water a boat lets people off from at the shore <paramref name="landing"/>; false when there is none within reach.</summary>
        public static bool TryWaterBy(in AiContext context, WorldCoord landing, out WorldCoord at)
        {
            at = landing;
            NavLayer water = MapFacts.WaterLayer(context.View);
            MapMetrics metrics = context.View.Map.Metrics;
            if (water == null || !WaterBy(metrics, water, metrics.CellOf(landing), out int wet, out _))
            {
                return false;
            }

            at = water.Grid.Metrics.CenterOf(wet);
            return true;
        }

        // The shore nearest `middle` on each sea.
        private static int FindQuays(MapMetrics metrics, NavLayer land, NavLayer water, CellCoord middle, int home, int reach, Span<Quay> quays)
        {
            int seas = 0;
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int away = (dx * dx) + (dz * dz);
                    if (away > reach * reach || !Shore(metrics, land, water, metrics.WrapCell(middle.X + dx, middle.Z + dz), home, out int dry, out int wet, out int sea))
                    {
                        continue;
                    }

                    int k = QuayOn(quays, seas, sea);
                    if (k == seas)
                    {
                        if (seas == MaxSeas)
                        {
                            continue;
                        }

                        seas++;
                    }
                    else if (away >= quays[k].Away)
                    {
                        continue;
                    }

                    quays[k] = new Quay { Sea = sea, Land = dry, Water = wet, Away = away };
                }
            }

            return seas;
        }

        private static int QuayOn(ReadOnlySpan<Quay> quays, int count, int sea)
        {
            int k = 0;
            while (k < count && quays[k].Sea != sea)
            {
                k++;
            }

            return k;
        }

        // A walkable cell of region `home` with a cell boats sail beside it.
        private static bool Shore(MapMetrics metrics, NavLayer land, NavLayer water, CellCoord cell, int home, out int dry, out int wet, out int sea)
        {
            wet = -1;
            sea = 0;
            dry = land.Grid.Metrics.NodeOf(metrics.CellCenter(cell));
            return land.Grid.IsUsable(dry) && land.Regions.RegionOf(dry) == home && WaterBy(metrics, water, cell, out wet, out sea);
        }

        private static bool WaterBy(MapMetrics metrics, NavLayer water, CellCoord cell, out int wet, out int sea)
        {
            for (int step = 1; step <= ShoreCells; step++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int along = (k & 1) == 0 ? step : -step;
                    wet = water.Grid.Metrics.NodeOf(metrics.CellCenter(k < 2 ? metrics.WrapCell(cell.X + along, cell.Z) : metrics.WrapCell(cell.X, cell.Z + along)));
                    if (water.Grid.IsUsable(wet))
                    {
                        sea = water.Regions.RegionOf(wet);
                        return sea != 0;
                    }
                }
            }

            wet = -1;
            sea = 0;
            return false;
        }

        // Where a wave boards on one sea (navigation nodes).
        private struct Quay
        {
            public int Sea;
            public int Land;
            public int Water;
            public int Away;
        }
    }
}
