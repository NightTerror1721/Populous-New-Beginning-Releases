using Populous.Presentation.Entities;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// The CPU twin of the billboard <c>Populous/EntitySprite</c> builds in its vertex stage (plan F6.3), so the picker
    /// tests the rectangle that is drawn: the foot point is bent with the planet, then the quad lies in the view plane
    /// through it (x along the camera's right, y along the camera's up, as the original draws sprites on screen), grown
    /// with depth for <see cref="PersonSizing.Original"/>. Any change to the shader's quad must be made here too
    /// (<c>PersonBillboardTests</c>).
    /// </summary>
    public static class PersonBillboard
    {
        /// <summary>
        /// A corner of the quad, in world space after the bend: <paramref name="u"/>, <paramref name="v"/> in 0 … 1 over
        /// the quad <paramref name="quad"/> (left, bottom, width, height around the foot, the shader's <c>_Quad</c>),
        /// scaled by <paramref name="scale"/> (<see cref="PersonSizingShader.ScaleAt"/>), around the bent foot.
        /// </summary>
        public static Vector3 Corner(Vector3 bentFoot, in CameraFrame frame, Vector4 quad, float scale, float u, float v)
        {
            float x = (quad.x + (u * quad.z)) * scale;
            float y = (quad.y + (v * quad.w)) * scale;
            return bentFoot + (frame.Right * x) + (frame.Up * y);
        }

        /// <summary>
        /// How far in front of the eye the shader measures the foot: along the view direction, after the bend (the
        /// shader's <c>-TransformWorldToView(BendVertex(foot)).z</c>).
        /// </summary>
        public static float FootDepth(Vector3 foot, in CameraFrame frame) => Vector3.Dot(frame.Bend(foot) - frame.Position, frame.Forward);
    }
}
