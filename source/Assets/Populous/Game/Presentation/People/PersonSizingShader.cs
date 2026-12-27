using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>The shader side of <see cref="PersonSizing"/>: one global read by <c>Populous/EntitySprite</c>.</summary>
    public static class PersonSizingShader
    {
        private static readonly int FocusDepthId = Shader.PropertyToID("_PeopleFocusDepth");

        /// <summary>
        /// Sets the sizing for this frame. <paramref name="focusDepth"/> is the distance from the eye to the view's focus
        /// along the view direction, in Unity units; with <see cref="PersonSizing.World"/> (or no depth) the billboards
        /// keep their world size.
        /// </summary>
        public static void Apply(PersonSizing sizing, float focusDepth) =>
            Shader.SetGlobalFloat(FocusDepthId, sizing == PersonSizing.Original && focusDepth > 0f ? focusDepth : 0f);

        /// <summary>
        /// How much bigger than its world size a billboard <paramref name="depth"/> in front of the eye is drawn (the same
        /// rule as the shader): depth / focus depth with <see cref="PersonSizing.Original"/>, 1 otherwise.
        /// </summary>
        public static float ScaleAt(PersonSizing sizing, float depth, float focusDepth) =>
            sizing == PersonSizing.Original && focusDepth > 0f ? Mathf.Max(depth, 0.01f) / focusDepth : 1f;
    }
}
