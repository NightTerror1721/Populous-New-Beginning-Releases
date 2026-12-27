using Populous.Presentation.Planet;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// How far the drawn area must reach so that nothing pops in at its edge (plan F3.22).
    /// <para>
    /// The planet bends down by d² / 2R at a distance d from the pivot (<see cref="PlanetCurvature"/>), and the eye sits
    /// at height h = e · sin(tilt), b = e · cos(tilt) behind the pivot (e the eye distance). Adding the same linear
    /// function to every height keeps straight lines straight, so it keeps what is in sight: shifted that way, the
    /// ground becomes a bowl centred under the eye, which sits h' = h + b² / 2R above it. There the sea-level horizon is
    /// √(2 · R · h') away and a peak of height p stays in sight √(2 · R · p) farther: S = their sum, measured from the
    /// eye. A point S from the eye in a direction θ off the view axis is √(S² + b² − 2 · S · b · cos θ) from the pivot,
    /// largest at the edge of the view.
    /// </para>
    /// The radius is that for the tallest peak (1,024 height units, 4 cells) at the widest angle in view, plus the soft
    /// rim, never below the preset's own radius and at most <see cref="MaxRadiusCells"/>. A flat view keeps the preset's.
    /// </summary>
    public static class HorizonRadius
    {
        /// <summary>Height of the tallest peak in cells (1,024 height units, 256 per cell).</summary>
        public const float PeakHeightCells = 4f;

        /// <summary>Width of the rim that fades into the sky, in cells.</summary>
        public const int RimCells = 3;

        /// <summary>Largest radius (the 1.5 patch draws at most 260 cells across).</summary>
        public const int MaxRadiusCells = 130;

        /// <summary>Added to half the horizontal field of view: the corners of the view reach a little wider on the ground.</summary>
        public const float AngleMarginDegrees = 10f;

        /// <summary>Height of the eye above the pivot for <paramref name="view"/>, in cells.</summary>
        public static float EyeHeightCells(in ViewPreset view) =>
            view.EyeDistanceCells * Mathf.Sin(view.PitchDegrees * Mathf.Deg2Rad);

        /// <summary>Horizontal distance from the eye to the pivot for <paramref name="view"/>, in cells.</summary>
        public static float EyeBackCells(in ViewPreset view) =>
            view.EyeDistanceCells * Mathf.Cos(view.PitchDegrees * Mathf.Deg2Rad);

        /// <summary>
        /// Distance from the eye at which a peak <paramref name="peakCells"/> high sinks below the horizon, in cells (S above).
        /// </summary>
        public static float SightFromEye(in ViewPreset view, in PlanetCurvature curvature, float peakCells)
        {
            float twoR = 2f * curvature.RadiusCells;
            float b = EyeBackCells(view);
            float lifted = Mathf.Max(0f, EyeHeightCells(view)) + (b * b / twoR);
            return Mathf.Sqrt(twoR * lifted) + Mathf.Sqrt(twoR * Mathf.Max(0f, peakCells));
        }

        /// <summary>
        /// The drawn radius in cells for <paramref name="view"/> on a planet of <paramref name="curvature"/>, seen with
        /// half a horizontal field of view of <paramref name="halfHorizontalFovDegrees"/>.
        /// </summary>
        public static int For(in ViewPreset view, in PlanetCurvature curvature, float halfHorizontalFovDegrees)
        {
            int preset = view.ViewRadius;
            if (curvature.IsFlat)
            {
                return preset;
            }

            float s = SightFromEye(view, curvature, PeakHeightCells);
            float b = EyeBackCells(view);
            float angle = Mathf.Clamp(halfHorizontalFovDegrees + AngleMarginDegrees, 0f, 90f) * Mathf.Deg2Rad;
            float fromPivot = Mathf.Sqrt(Mathf.Max(0f, (s * s) + (b * b) - (2f * s * b * Mathf.Cos(angle))));
            return Mathf.Clamp(Mathf.CeilToInt(fromPivot) + RimCells, preset, MaxRadiusCells);
        }
    }
}
