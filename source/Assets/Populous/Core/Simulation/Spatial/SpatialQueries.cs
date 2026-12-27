using Populous.Core.Collections;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Spatial
{
    /// <summary>
    /// "What is near here?" over one pool and its <see cref="SpatialIndex"/>, in O(cells touched), correct across the
    /// wrapped map edge. Cells are visited row by row from (cx − r, cz − r), wrapping with the cell mask; inside a cell,
    /// in list order; so a query returns the same entities in the same order on every machine. Allocation-free.
    /// </summary>
    public static class SpatialQueries
    {
        /// <summary>
        /// The live entities of <paramref name="pool"/> within <paramref name="radiusUnits"/> world units of
        /// <paramref name="center"/> (exact wrapped distance), of <paramref name="owner"/> only when it is given, appended
        /// to <paramref name="results"/> until it is full. Returns how many matched, which may exceed what fit.
        /// </summary>
        public static int InRadius<T, TAccess>(EntityPool<T> pool, SpatialIndex index, WorldCoord center, int radiusUnits,
            FixedList<EntityId> results, TribeId? owner = null)
            where T : struct
            where TAccess : struct, IEntityAccess<T>
        {
            if (radiusUnits < 0)
            {
                return 0;
            }

            TAccess access = default;
            MapMetrics metrics = index.Metrics;
            CellCoord centerCell = metrics.CellOf(center);
            int radiusCells = CellsFor(radiusUnits, metrics);
            int span = SpanFor(radiusCells, metrics);
            bool filterOwner = owner.HasValue;
            TribeId wanted = owner.GetValueOrDefault();
            int matched = 0;

            for (int dz = 0; dz < span; dz++)
            {
                int z = centerCell.Z - radiusCells + dz;
                for (int dx = 0; dx < span; dx++)
                {
                    int cell = metrics.CellIndex(new CellCoord(centerCell.X - radiusCells + dx, z));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref T data = ref pool.AtSlot(slot);
                        if (filterOwner && access.OwnerOf(in data) != wanted)
                        {
                            continue;
                        }
                        if (!metrics.IsWithinUnits(center, access.TransformOf(ref data).Position, radiusUnits))
                        {
                            continue;
                        }
                        matched++;
                        results.TryAdd(pool.IdAt(slot));
                    }
                }
            }
            return matched;
        }

        /// <summary>
        /// The live entity of <paramref name="pool"/> nearest to <paramref name="center"/> within
        /// <paramref name="maxRadiusUnits"/> (exact wrapped distance; ties go to the lower slot), or
        /// <see cref="EntityId.None"/>.
        /// </summary>
        public static EntityId Nearest<T, TAccess>(EntityPool<T> pool, SpatialIndex index, WorldCoord center, int maxRadiusUnits)
            where T : struct
            where TAccess : struct, IEntityAccess<T>
        {
            if (maxRadiusUnits < 0)
            {
                return EntityId.None;
            }

            TAccess access = default;
            MapMetrics metrics = index.Metrics;
            CellCoord centerCell = metrics.CellOf(center);
            int radiusCells = CellsFor(maxRadiusUnits, metrics);
            int span = SpanFor(radiusCells, metrics);
            int bestSlot = SpatialIndex.None;
            long bestDistance = long.MaxValue;

            for (int dz = 0; dz < span; dz++)
            {
                int z = centerCell.Z - radiusCells + dz;
                for (int dx = 0; dx < span; dx++)
                {
                    int cell = metrics.CellIndex(new CellCoord(centerCell.X - radiusCells + dx, z));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        WorldCoord position = access.TransformOf(ref pool.AtSlot(slot)).Position;
                        if (!metrics.IsWithinUnits(center, position, maxRadiusUnits))
                        {
                            continue;
                        }
                        long distance = metrics.DistanceSquaredRaw(center, position);
                        if (distance < bestDistance || (distance == bestDistance && slot < bestSlot))
                        {
                            bestDistance = distance;
                            bestSlot = slot;
                        }
                    }
                }
            }
            return bestSlot == SpatialIndex.None ? EntityId.None : pool.IdAt(bestSlot);
        }

        // Cells to look at on each side of the centre cell: ceil(radius / cell), at most the whole map.
        private static int CellsFor(int radiusUnits, in MapMetrics metrics)
        {
            long cells = ((long)radiusUnits + MapMetrics.UnitsPerCell - 1) >> MapMetrics.UnitsPerCellShift;
            return cells > metrics.CellsPerSide ? metrics.CellsPerSide : (int)cells;
        }

        // Cells per row of the square visited: 2r + 1, but never more than the map, so no cell is visited twice.
        private static int SpanFor(int radiusCells, in MapMetrics metrics)
        {
            int span = 2 * radiusCells + 1;
            return span > metrics.CellsPerSide ? metrics.CellsPerSide : span;
        }
    }
}
