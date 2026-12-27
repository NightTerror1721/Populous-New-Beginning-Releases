using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// Front faces only; depth for the painter's order; a light level.
    /// </summary>
    public static class BuildingProjection
    {
        /// <summary>Angle steps to radians.</summary>
        public const float StepToRadians = Mathf.PI * 2f / 2048f;

        /// <summary>
        /// Projects face <paramref name="face"/>; false when it shows nothing (back face, or shrunk away). <paramref name="points"/>
        /// receives its corners (virtual px, y down), <paramref name="depth"/> the sum of its first three corners' depth
        /// (larger = farther), <paramref name="light"/> a brightness 0 … 1.
        /// </summary>
        public static bool Project(AnnounceModel model, int face, in BuildingFace state, in BuildingPose pose, Vector2 button,
            Vector2[] points, Vector3[] scratch, out float depth, out float light)
        {
            depth = 0f;
            light = 1f;
            int first = model.FaceStarts[face];
            int count = model.CornerCount(face);
            for (int i = 0; i < count; i++)
            {
                scratch[i] = model.Corners[first + i];
            }

            bool flying = (state.Flags & 1) != 0;
            if (!pose.Whole)
            {
                if ((state.Flags & 3) == 0 && state.Offset != 0)
                {
                    float h = (Mathf.Atan2(scratch[0].x, scratch[0].z) / StepToRadians) - state.Spin;
                    float dx = Mathf.Sin(h * StepToRadians) * state.Offset;
                    float dz = Mathf.Cos(h * StepToRadians) * state.Offset;
                    for (int i = 0; i < count; i++)
                    {
                        scratch[i].x += dx;
                        scratch[i].z += dz;
                    }
                }

                if (state.A1 != 0 || state.A2 != 0 || state.A3 != 0)
                {
                    Quaternion tumble = Quaternion.AngleAxis(state.A3 * 360f / 2048f, Vector3.forward)
                        * Quaternion.AngleAxis(state.A2 * 360f / 2048f, Vector3.right) * Quaternion.AngleAxis(state.A1 * 360f / 2048f, Vector3.up);
                    Vector3 centre = Vector3.zero;
                    for (int i = 0; i < count; i++)
                    {
                        centre += scratch[i];
                    }

                    centre /= count;
                    for (int i = 0; i < count; i++)
                    {
                        scratch[i] = (tumble * (scratch[i] - centre)) + centre;
                    }
                }
            }

            float spin = flying && !pose.Whole ? state.Spin : pose.Spin;
            float yaw = -spin * StepToRadians;
            float pitch = pose.Pitch * StepToRadians;
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw), cp = Mathf.Cos(pitch), sp = Mathf.Sin(pitch);
            float scale = pose.Distance;
            if (flying && !pose.Whole)
            {
                scale = state.Counter < 1 ? 0f : pose.Distance - (pose.Distance / state.Counter);
            }

            if (scale <= 0f)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 v = scratch[i];
                float x = (v.x * cy) + (v.z * sy);
                float z = (-v.x * sy) + (v.z * cy);
                float y = (v.y * cp) - (z * sp);
                float zz = (v.y * sp) + (z * cp);
                scratch[i] = new Vector3(x, y, zz);
                points[i] = new Vector2(pose.Position.x + (x * scale / 256f), pose.Position.y - (y * scale / 256f));
            }

            if (flying && !pose.Whole && state.Counter != 0)
            {
                float pull = (11 - state.Counter) / 10f;
                Vector2 slide = (button - points[0]) * pull;
                for (int i = 0; i < count; i++)
                {
                    points[i] += slide;
                }
            }

            depth = scratch[0].z + scratch[1].z + scratch[2].z;
            Vector2 e1 = points[1] - points[0], e2 = points[2] - points[0];
            if ((e1.x * e2.y) - (e1.y * e2.x) <= 0f)
            {
                return false; // back face (front faces turn clockwise on a y-up screen, as Unity culls them)
            }

            Vector3 normal = Vector3.Cross(scratch[1] - scratch[0], scratch[2] - scratch[0]).normalized;
            light = 0.55f + (0.45f * Mathf.Abs(normal.z));
            if (scratch[0].z >= 400f)
            {
                light -= 20f / 63f;
            }
            else if (scratch[0].z < -399f)
            {
                light += 4f / 63f;
            }

            light = Mathf.Clamp01(light);
            return true;
        }
    }
}
