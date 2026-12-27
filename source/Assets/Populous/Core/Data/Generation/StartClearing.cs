using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Clears the ground of the buildings a match starts with: every tree and plant on a building's footprint (body and
    /// margin) goes to the centre of the nearest free land cell that is no nearer to a start than it was. Moved, never
    /// removed: triggers and links name placements by index, and the map keeps its wood. Deterministic.
    /// </summary>
    public static class StartClearing
    {
        /// <summary>Farthest ring of cells a tree may move.</summary>
        public const int MaxRings = 24;

        /// <summary>Moves the plants of <paramref name="placements"/> off its buildings; returns how many moved.</summary>
        /// <param name="placements">The level's placements, buildings included; changed in place.</param>
        /// <param name="heights">The level's ground.</param>
        /// <param name="starts">The tribes' start cells, whose reincarnation area stays clear.</param>
        /// <param name="footprints">The buildings' footprints (null = every building 5 × 5).</param>
        public static int Clear(List<LevelPlacement> placements, TerrainHeights heights, IReadOnlyList<CellCoord> starts,
            StartBase.FootprintOf footprints)
        {
            if (placements == null)
            {
                throw new ArgumentNullException(nameof(placements));
            }

            if (heights == null)
            {
                throw new ArgumentNullException(nameof(heights));
            }

            int side = heights.Side;
            byte[] taken = null;
            int moved = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                LevelPlacement p = placements[i];
                if (!IsPlant(p))
                {
                    continue;
                }

                taken ??= StartBase.Taken(placements, side, footprints);
                CellCoord cell = CellOf(p.Position);
                if (!StartBase.IsFootprint(taken, side, cell)
                    || !TryFindFree(heights, starts, taken, cell, out CellCoord free))
                {
                    continue;
                }

                StartBase.Mark(taken, side, free);
                placements[i] = new LevelPlacement(p.Kind, p.DefinitionId, p.Owner, StartBase.Centre(free), p.Heading, p.Variant, p.Target, p.Script);
                moved++;
            }

            return moved;
        }

        /// <summary>A tree or a plant, which makes way for a building.</summary>
        internal static bool IsPlant(EntityKind kind, string definition) => kind == EntityKind.Scenery
            && (definition.StartsWith("tree-", StringComparison.Ordinal) || definition.StartsWith("plant-", StringComparison.Ordinal));

        private static bool IsPlant(in LevelPlacement p) => IsPlant(p.Kind, p.DefinitionId);

        // The free cell nearest to `from` (the first one in row order among equals) that is no nearer to any start.
        private static bool TryFindFree(TerrainHeights heights, IReadOnlyList<CellCoord> starts, byte[] taken, CellCoord from, out CellCoord free)
        {
            int side = heights.Side;
            int reach = Math.Min(MaxRings, (side - 1) / 2);
            int startDistance = NearestStart(starts, from, side);
            int best = int.MaxValue;
            free = from;
            for (int ring = 1; ring <= reach && ring * ring < best; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    int step = Math.Abs(dz) == ring ? 1 : 2 * ring;
                    for (int dx = -ring; dx <= ring; dx += step)
                    {
                        int distance = (dx * dx) + (dz * dz);
                        var cell = new CellCoord(TorusMath.Wrap(from.X + dx, side), TorusMath.Wrap(from.Z + dz, side));
                        if (distance < best && taken[(cell.Z * side) + cell.X] == 0 && StartBase.IsLand(heights, cell)
                            && NearestStart(starts, cell, side) >= startDistance && !OnSiteArea(starts, cell, side))
                        {
                            best = distance;
                            free = cell;
                        }
                    }
                }
            }

            return best != int.MaxValue;
        }

        private static int NearestStart(IReadOnlyList<CellCoord> starts, CellCoord cell, int side)
        {
            int nearest = int.MaxValue;
            for (int i = 0; starts != null && i < starts.Count; i++)
            {
                int dx = TorusMath.WrapDelta(starts[i].X, cell.X, side), dz = TorusMath.WrapDelta(starts[i].Z, cell.Z, side);
                nearest = Math.Min(nearest, (dx * dx) + (dz * dz));
            }

            return nearest;
        }

        private static bool OnSiteArea(IReadOnlyList<CellCoord> starts, CellCoord cell, int side)
        {
            for (int i = 0; starts != null && i < starts.Count; i++)
            {
                // The area is symmetric: the unsigned distance is enough.
                if (StartBase.OnSiteArea(TorusMath.WrapDelta(starts[i].X, cell.X, side), TorusMath.WrapDelta(starts[i].Z, cell.Z, side)))
                {
                    return true;
                }
            }

            return false;
        }

        private static CellCoord CellOf(WorldCoord p) =>
            new CellCoord(p.UnitsX / MapMetrics.UnitsPerCell, p.UnitsZ / MapMetrics.UnitsPerCell);
    }
}
