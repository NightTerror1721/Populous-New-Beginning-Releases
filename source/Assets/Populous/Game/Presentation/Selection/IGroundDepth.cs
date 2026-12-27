namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The depth of the drawn terrain on a screen point, for hiding what the ground covers from the pointer (people on the far
    /// side of the planet or behind a hill were outlined and selectable through the ground).
    /// </summary>
    public interface IGroundDepth
    {
        /// <summary>
        /// The depth (along the camera's forward axis, as <see cref="ScreenRect.Depth"/>) where the ray through
        /// <paramref name="screen"/> first meets the drawn terrain; false when it meets none (sky, beyond the disc).
        /// </summary>
        bool TryGroundDepth(UnityEngine.Vector2 screen, out float depth);
    }
}
