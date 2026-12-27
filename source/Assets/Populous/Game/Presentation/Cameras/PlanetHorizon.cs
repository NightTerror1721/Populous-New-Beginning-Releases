using Populous.Presentation.Planet;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Where the planet's rim is drawn on the screen (plan F3.26), so the sky can reach down to it. Walks straight ahead
    /// from the pivot along the ground, bends each point as the terrain shader does (<see cref="PlanetCurvature.Bend"/>)
    /// up to the drawn radius, and keeps the highest screen row: on the bent planet that is the horizon (where the
    /// ground turns away from the eye), or the disc's edge when the disc ends first. Points to the sides are nearer the
    /// eye, so they never show higher. No allocation.
    /// </summary>
    public static class PlanetHorizon
    {
        /// <summary>Spacing of the points tried, in cells.</summary>
        public const float StepCells = 0.25f;

        /// <summary>
        /// Row from the top of a screen <paramref name="screenHeight"/> pixels high where the rim is drawn (negative when
        /// it is above the screen, so no sky shows), for a camera of <paramref name="viewProjection"/> (projection ×
        /// world-to-camera) with axes <paramref name="right"/>, <paramref name="up"/>, <paramref name="forward"/>.
        /// </summary>
        public static float RimRowFromTop(in Matrix4x4 viewProjection, Vector2 focusCells, in PlanetCurvature curvature,
            Vector3 right, Vector3 up, Vector3 forward, float radiusCells, float screenHeight)
        {
            var ahead = new Vector2(forward.x, forward.z);
            if (ahead.sqrMagnitude < 1e-8f)
            {
                return -screenHeight;                                 // straight down: no horizon in view
            }

            ahead.Normalize();
            var pivot = new Vector3(focusCells.x, 0f, focusCells.y);
            float highest = float.MaxValue;
            for (float d = 0f; d <= radiusCells; d += StepCells)
            {
                Vector3 flat = pivot + new Vector3(ahead.x * d, 0f, ahead.y * d);
                Vector3 drawn = curvature.Bend(flat, focusCells, right, up, forward);
                Vector4 clip = viewProjection * new Vector4(drawn.x, drawn.y, drawn.z, 1f);
                if (clip.w <= 1e-5f)
                {
                    continue;
                }

                float rowFromTop = (0.5f - (0.5f * clip.y / clip.w)) * screenHeight;
                highest = Mathf.Min(highest, rowFromTop);
            }

            return highest == float.MaxValue ? -screenHeight : highest;
        }
    }
}
