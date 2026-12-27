using System;
using UnityEngine;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// The map wraps at its edges, so one chunk may have to be drawn at several places around the focus: at its own
    /// position, or shifted by whole map sizes (plan F3.8). This picks every copy whose rectangle comes within the view
    /// radius of the focus: one in most cases, more on a small map seen with a wide view. No allocation.
    /// </summary>
    public static class WrapPlacement
    {
        /// <summary>
        /// Writes into <paramref name="output"/> the offsets (in cells, multiples of <paramref name="mapCells"/>) at
        /// which the chunk <paramref name="chunkCells"/> must be drawn so that every part of it within
        /// <paramref name="viewRadiusCells"/> of <paramref name="focusCells"/> appears, and returns how many.
        /// </summary>
        /// <param name="focusCells">Focus, in cells (any copy of the map).</param>
        /// <param name="chunkCells">The chunk's rectangle in cells, inside the first copy of the map.</param>
        /// <param name="mapCells">Cells per map side.</param>
        /// <param name="viewRadiusCells">Radius of the drawn disc, in cells (≥ 0).</param>
        /// <param name="output">Room for the offsets; <see cref="MaxOffsets"/> says how much is enough.</param>
        /// <exception cref="ArgumentOutOfRangeException">A map size ≤ 0 or a negative radius.</exception>
        /// <exception cref="ArgumentException"><paramref name="output"/> is too small.</exception>
        public static int Offsets(Vector2 focusCells, Rect chunkCells, float mapCells, float viewRadiusCells, Span<Vector2> output)
        {
            if (mapCells <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mapCells), mapCells, "the map has at least one cell");
            }

            if (viewRadiusCells < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(viewRadiusCells), viewRadiusCells, "the radius cannot be negative");
            }

            int firstX = FirstCopy(focusCells.x, chunkCells.xMax, mapCells, viewRadiusCells);
            int lastX = LastCopy(focusCells.x, chunkCells.xMin, mapCells, viewRadiusCells);
            int firstZ = FirstCopy(focusCells.y, chunkCells.yMax, mapCells, viewRadiusCells);
            int lastZ = LastCopy(focusCells.y, chunkCells.yMin, mapCells, viewRadiusCells);
            float radiusSquared = viewRadiusCells * viewRadiusCells;
            int count = 0;
            for (int kz = firstZ; kz <= lastZ; kz++)
            {
                float dz = Gap(focusCells.y, chunkCells.yMin + (kz * mapCells), chunkCells.yMax + (kz * mapCells));
                for (int kx = firstX; kx <= lastX; kx++)
                {
                    float dx = Gap(focusCells.x, chunkCells.xMin + (kx * mapCells), chunkCells.xMax + (kx * mapCells));
                    if ((dx * dx) + (dz * dz) > radiusSquared)
                    {
                        continue;
                    }

                    if (count == output.Length)
                    {
                        throw new ArgumentException("the output holds " + output.Length + " offsets; more copies are visible", nameof(output));
                    }

                    output[count++] = new Vector2(kx * mapCells, kz * mapCells);
                }
            }

            return count;
        }

        /// <summary>Most offsets <see cref="Offsets"/> can return for a chunk of this side, map and radius.</summary>
        public static int MaxOffsets(float chunkCells, float mapCells, float viewRadiusCells)
        {
            // Copies of one axis interval overlapping a window of 2r: at most ceil((2r + chunk) / map) + 1.
            int perAxis = Mathf.CeilToInt(((2f * viewRadiusCells) + chunkCells) / mapCells) + 1;
            return perAxis * perAxis;
        }

        // Smallest k with chunkMax + k·map ≥ focus − r.
        private static int FirstCopy(float focus, float chunkMax, float map, float radius) =>
            Mathf.CeilToInt((focus - radius - chunkMax) / map);

        // Largest k with chunkMin + k·map ≤ focus + r.
        private static int LastCopy(float focus, float chunkMin, float map, float radius) =>
            Mathf.FloorToInt((focus + radius - chunkMin) / map);

        // Distance from a point to an interval along one axis (0 inside).
        private static float Gap(float value, float min, float max) =>
            value < min ? min - value : (value > max ? value - max : 0f);
    }
}
