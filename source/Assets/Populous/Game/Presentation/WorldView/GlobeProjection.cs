using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// The World View's projection: the map offset d (cells) from the globe centre lies at the angle θ = 2·atan(|d| / C) from
    /// the front of the sphere (C = 40 cells on a 128 map, so |d| ≤ C is the front half), wrapping on the torus map, so turning
    /// the globe only moves the centre. Sphere x = east (+x cells), y = north (+z cells), z = towards the viewer. Screen radius
    /// of a point = R·sin θ.
    /// </summary>
    public static class GlobeProjection
    {
        /// <summary>The original's C on its 128-cell map (0x5000 / 512).</summary>
        public const float OriginalHalfCells = 40f;

        /// <summary>The globe's radius as a share of the viewport height.</summary>
        public const float RadiusOfHeight = 0.4f;

        /// <summary>The zoom the globe first opens with: 65 % of the viewport height (0.1.7; the original, 80 %, seemed too near).</summary>
        public const float StartZoom = 0.65f / (2f * RadiusOfHeight);

        /// <summary>C for a map of <paramref name="side"/> cells (40 at 128; scaled with the side).</summary>
        public static float HalfCells(float side) => OriginalHalfCells * side / 128f;

        /// <summary>The globe radius in pixels for a viewport <paramref name="height"/> pixels high and <paramref name="zoom"/>.</summary>
        public static float RadiusPixels(float height, float zoom) => RadiusOfHeight * height * zoom;

        /// <summary>Screen pixels per cell at the centre of a globe of radius <paramref name="radius"/>: R / (C / 2).</summary>
        public static float PixelsPerCellAtCentre(float radius, float halfCells) => 2f * radius / halfCells;

        /// <summary>The angle from the front of a point <paramref name="distance"/> cells from the centre.</summary>
        public static float AngleOf(float distance, float halfCells) => 2f * Mathf.Atan(distance / halfCells);

        /// <summary>The distance in cells of a point at <paramref name="angle"/> from the front.</summary>
        public static float DistanceOf(float angle, float halfCells) => halfCells * Mathf.Tan(0.5f * angle);

        /// <summary>The shortest offset from <paramref name="from"/> to <paramref name="to"/> on a torus of <paramref name="side"/> cells.</summary>
        public static Vector2 WrapDelta(Vector2 from, Vector2 to, float side) =>
            new Vector2(WrapSigned(to.x - from.x, side), WrapSigned(to.y - from.y, side));

        /// <summary><paramref name="value"/> wrapped into [−side / 2, side / 2).</summary>
        public static float WrapSigned(float value, float side)
        {
            float half = 0.5f * side;
            return value - (Mathf.Floor((value + half) / side) * side);
        }

        /// <summary><paramref name="cell"/> wrapped into [0, side).</summary>
        public static Vector2 Wrap(Vector2 cell, float side) => new Vector2(Mathf.Repeat(cell.x, side), Mathf.Repeat(cell.y, side));

        /// <summary>The unit sphere point of the map offset <paramref name="offset"/> (cells).</summary>
        public static Vector3 SphereOf(Vector2 offset, float halfCells)
        {
            float d = offset.magnitude;
            if (d < 1e-6f)
            {
                return new Vector3(0f, 0f, 1f);
            }

            float theta = AngleOf(d, halfCells);
            float s = Mathf.Sin(theta) / d;
            return new Vector3(offset.x * s, offset.y * s, Mathf.Cos(theta));
        }

        /// <summary>The screen offset in pixels from the globe centre of the map offset <paramref name="offset"/>.</summary>
        public static Vector2 ScreenOf(Vector2 offset, float halfCells, float radius)
        {
            Vector3 p = SphereOf(offset, halfCells);
            return new Vector2(p.x, p.y) * radius;
        }

        /// <summary>
        /// The map offset (cells) seen at <paramref name="screen"/> pixels from the globe centre, or false off the globe.
        /// </summary>
        public static bool TryOffsetOf(Vector2 screen, float halfCells, float radius, out Vector2 offset)
        {
            offset = default;
            if (radius <= 0f)
            {
                return false;
            }

            Vector2 q = screen / radius;
            float r = q.magnitude;
            if (r > 1f)
            {
                return false;
            }

            if (r < 1e-6f)
            {
                return true;
            }

            float theta = Mathf.Asin(r);
            offset = q / r * DistanceOf(theta, halfCells);
            return true;
        }

        /// <summary>The cell seen at <paramref name="screen"/> pixels from the centre of a globe centred on <paramref name="centre"/>.</summary>
        public static bool TryCellOf(Vector2 screen, Vector2 centre, float side, float radius, out Vector2 cell)
        {
            if (!TryOffsetOf(screen, HalfCells(side), radius, out Vector2 offset))
            {
                cell = default;
                return false;
            }

            cell = Wrap(centre + offset, side);
            return true;
        }

        /// <summary>The ease in-out of the transitions (smoothstep).</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - (2f * t));
        }
    }
}
