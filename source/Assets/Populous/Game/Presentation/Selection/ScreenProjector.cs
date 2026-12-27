using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// World point → screen pixel for one camera and frame (plan F6.3): the same maths as
    /// <c>Camera.WorldToScreenPoint</c>, done in C# with the matrices taken once, so picking thousands of people does not
    /// call into the engine per corner. Pixels have their origin at the bottom left, like the pointer.
    /// </summary>
    public readonly struct ScreenProjector
    {
        private readonly Matrix4x4 _viewProjection;

        public ScreenProjector(Matrix4x4 viewProjection, Rect pixelRect)
        {
            _viewProjection = viewProjection;
            PixelRect = pixelRect;
        }

        /// <summary>The projector of <paramref name="camera"/> as it is now.</summary>
        public static ScreenProjector For(Camera camera) =>
            new ScreenProjector(camera.projectionMatrix * camera.worldToCameraMatrix, camera.pixelRect);

        /// <summary>The camera's area on screen, pixels.</summary>
        public Rect PixelRect { get; }

        /// <summary>
        /// The pixel of <paramref name="world"/> and its depth in front of the eye; false when it is behind the eye (or on
        /// its plane).
        /// </summary>
        public bool TryProject(Vector3 world, out Vector2 screen, out float depth)
        {
            Vector4 clip = _viewProjection * new Vector4(world.x, world.y, world.z, 1f);
            depth = clip.w;
            if (clip.w <= 1e-5f)
            {
                screen = default;
                return false;
            }

            float inverse = 1f / clip.w;
            screen = new Vector2(PixelRect.x + (((clip.x * inverse) + 1f) * 0.5f * PixelRect.width),
                PixelRect.y + (((clip.y * inverse) + 1f) * 0.5f * PixelRect.height));
            return true;
        }
    }
}
