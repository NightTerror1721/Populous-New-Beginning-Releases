using System;
using Populous.AI.MapAnalysis;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Where an explorer learns most: the place with the most unexplored land round it for the way there. Every search answers from what the
    /// tribe has explored (<see cref="ExploredMap"/>), never from what is really there.
    /// </summary>
    internal static class ExplorationTargets
    {
        /// <summary>Land mass of a search over any land (from the air).</summary>
        public const int AnyLand = -2; // not -1: that is water, no land mass at all

        // Coarse cells to each side that count as "round" a place: about what an explorer walking there and on uncovers.
        private const int GainRadius = 2;

        // What a boat uncovers from the water in front of a coast, in coarse cells to each side.
        private const int ShoreRadius = 1;

        // Farthest from the shore a boat looks at it, in cells (people see five).
        private const int MostOut = 3;

        // How far from a point its water is looked for, in navigation nodes.
        private const int ShoreNodes = 4;

        // Added to every distance, in cells: otherwise the nearest scrap always beats a whole unexplored valley.
        private const int NearCells = 12;

        // Another explorer's place pushes this one's away up to so many cells; each cell nearer counts as SpreadWeight more to walk.
        private const int SpreadCells = 24;
        private const int SpreadWeight = 2;

        /// <summary>True when coarse cell <paramref name="index"/> is land of <paramref name="landmass"/> (or land at all, <see cref="AnyLand"/>).</summary>
        public static bool IsOn(MapFacts map, int index, int landmass) =>
            landmass == AnyLand ? map.LandmassOfCell[index] >= 0 : map.LandmassOfCell[index] == landmass;

        /// <summary>
        /// The best unexplored place on <paramref name="landmass"/> from <paramref name="from"/>, away from <paramref name="others"/> (where the
        /// other explorers go) and with the danger there at most <paramref name="risk"/> percent.
        /// </summary>
        public static bool TryOnLand(
            in AiContext context, ExploredMap explored, int landmass, WorldCoord from, int risk, ReadOnlySpan<WorldCoord> others, out WorldCoord target)
        {
            MapFacts map = context.Map;
            target = default;
            long best = 0;
            for (int index = 0; index < map.CellCount; index++)
            {
                if (explored.Has(index) || !IsOn(map, index, landmass))
                {
                    continue;
                }

                WorldCoord at = map.CoarseCentre(index);
                long score = Score(explored.UnexploredRound(map, index, GainRadius, landmass), Way(context.View.Map.Metrics, from, at, others));
                if (score > best && EconomyModule.DangerPercent(context, at) <= risk)
                {
                    best = score;
                    target = at;
                }
            }

            return best > 0;
        }

        /// <summary>
        /// The best water in front of an unexplored coast of <paramref name="sea"/> to sail to from <paramref name="from"/>: a little out at sea,
        /// where the driver stays aboard (by the shore itself he would jump off, and lose the boat to whoever comes). With
        /// <paramref name="aboard"/> (from is a boat's place) only what that boat can sail to.
        /// </summary>
        public static bool TryFromSea(in AiContext context, ExploredMap explored, int sea, WorldCoord from, bool aboard, out WorldCoord target)
        {
            MapFacts map = context.Map;
            NavLayer water = MapFacts.WaterLayer(context.View);
            int sailing = aboard && water != null ? WaterAt(water, from) : 0; // 0 = any water
            target = default;
            long best = 0;
            for (int i = 0; sea >= 0 && i < map.CoastCount; i++)
            {
                ref readonly CoastPoint coast = ref map.CoastAt(i);
                if (coast.SeaGroup != sea || !map.OpensToSea(context.View, coast.Water))
                {
                    continue;
                }

                WorldCoord at = OutAtSea(context.View, in coast);
                if (sailing != 0 && WaterAt(water, at) != sailing)
                {
                    continue; // another sea
                }

                int index = map.CoarseIndex(at);
                if (explored.UnexploredRound(map, index, ShoreRadius, AnyLand) == 0)
                {
                    continue; // what is left there lies inland: a boat learns nothing more
                }

                long score = Score(
                    explored.UnexploredRound(map, index, GainRadius, AnyLand), Way(context.View.Map.Metrics, from, at, ReadOnlySpan<WorldCoord>.Empty));
                if (score > best)
                {
                    best = score;
                    target = at;
                }
            }

            return best > 0;
        }

        private static int WaterAt(NavLayer water, WorldCoord at)
        {
            int node = water.NearestUsable(water.Grid.Metrics.NodeOf(at), ShoreNodes);
            return node < 0 ? 0 : water.Regions.RegionOf(node);
        }

        // The first cell of open sea straight out from the shore, or the water side of the coast in a narrow place.
        private static WorldCoord OutAtSea(IWorldView view, in CoastPoint coast)
        {
            MapMetrics metrics = view.Map.Metrics;
            WorldOffset step = metrics.Offset(coast.Land, coast.Water);
            WorldCoord at = coast.Water;
            while (metrics.IsWithinUnits(at, coast.Water, MostOut * MapMetrics.UnitsPerCell) && step != WorldOffset.Zero)
            {
                if (ShoreShapes.ClassOf(view.Map.Cells[metrics.CellOf(at)].Shore) == TerrainClass.Sea)
                {
                    return at;
                }

                at = metrics.Wrap(at + step);
            }

            return coast.Water;
        }

        /// <summary>
        /// The unexplored land nearest to <paramref name="from"/> on any land mass but <paramref name="home"/>: those by <paramref name="sea"/>,
        /// or all of them with -1.
        /// </summary>
        public static bool TryNearestAbroad(in AiContext context, ExploredMap explored, int home, int sea, WorldCoord from, out WorldCoord target)
        {
            MapFacts map = context.Map;
            MapMetrics metrics = context.View.Map.Metrics;
            target = default;
            int nearest = int.MaxValue;
            for (int index = 0; index < map.CellCount; index++)
            {
                int mass = map.LandmassOfCell[index];
                if (explored.Has(index) || mass < 0 || mass == home || (sea >= 0 && map.LandmassAt(mass).SeaGroup != sea))
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(from, map.CoarseCentre(index));
                if (distance < nearest)
                {
                    nearest = distance;
                    target = map.CoarseCentre(index);
                }
            }

            return nearest < int.MaxValue;
        }

        private static long Score(int gain, long cells) => gain * 10000L / (cells + NearCells);

        private static long Way(MapMetrics metrics, WorldCoord from, WorldCoord to, ReadOnlySpan<WorldCoord> others)
        {
            long cells = metrics.DistanceUnits(from, to) / MapMetrics.UnitsPerCell;
            for (int i = 0; i < others.Length; i++)
            {
                cells += Math.Max(0, SpreadCells - (metrics.DistanceUnits(others[i], to) / MapMetrics.UnitsPerCell)) * SpreadWeight;
            }

            return cells;
        }
    }
}
