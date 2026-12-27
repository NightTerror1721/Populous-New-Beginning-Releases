using System;
using Populous.Core.Spatial;
using UnityEngine;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// How much the flat map bends into a planet: a vertex at distance d from the pivot, measured in the camera's right/forward
    /// plane, drops by d² / (2R) along the camera's up axis. The original uses K = 46,000 in its normal view, i.e. R = 2²¹ / K
    /// ≈ 45.6 cells on a 128 map; other map sizes scale R by N / 128 (plan Q12) so they look like smaller or bigger planets.
    /// The shader twin is <c>PlanetCurvature.hlsl</c>.
    /// </summary>
    public readonly struct PlanetCurvature
    {
        /// <summary>The original's curvature constant in the normal view (<c>VCONFIG0.DAT</c>, preset 0).</summary>
        public const int OriginalK = 46000;

        /// <summary>Radius in cells on a 128 map for the original's K: 2²¹ / K.</summary>
        public const float OriginalRadiusAt128 = (1 << 21) / (float)OriginalK;

        private const int ReferenceSide = 128;

        /// <summary>A curvature of <paramref name="radiusCellsAt128"/> cells on a 128 map, scaled to <paramref name="metrics"/>; 0 = flat.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative radius.</exception>
        public PlanetCurvature(float radiusCellsAt128, in MapMetrics metrics)
        {
            if (radiusCellsAt128 < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radiusCellsAt128), radiusCellsAt128, "the radius cannot be negative");
            }

            RadiusCells = radiusCellsAt128 * metrics.CellsPerSide / ReferenceSide;
        }

        /// <summary>The original's curvature for a map of <paramref name="metrics"/>.</summary>
        public static PlanetCurvature Original(in MapMetrics metrics) => new PlanetCurvature(OriginalRadiusAt128, metrics);

        /// <summary>Radius in cells for this map; 0 = flat.</summary>
        public float RadiusCells { get; }

        /// <summary>True when the map is drawn flat.</summary>
        public bool IsFlat => RadiusCells <= 0f;

        /// <summary>Drop, in cells, of a point <paramref name="distanceCells"/> from the pivot: d² / (2R).</summary>
        public float Drop(float distanceCells) => IsFlat ? 0f : distanceCells * distanceCells / (2f * RadiusCells);

        /// <summary>
        /// Where the shader draws <paramref name="positionWS"/> for a camera with axes <paramref name="right"/>,
        /// <paramref name="up"/> and <paramref name="forward"/> around the pivot <paramref name="focusCells"/>
        /// (the CPU twin of <c>BendVertex</c>, for picking and tests).
        /// </summary>
        public Vector3 Bend(Vector3 positionWS, Vector2 focusCells, Vector3 right, Vector3 up, Vector3 forward)
        {
            Vector3 fromPivot = positionWS - new Vector3(focusCells.x, 0f, focusCells.y);
            float x = Vector3.Dot(fromPivot, right);
            float z = Vector3.Dot(fromPivot, forward);
            return positionWS - (up * Drop(Mathf.Sqrt((x * x) + (z * z))));
        }
    }
}
