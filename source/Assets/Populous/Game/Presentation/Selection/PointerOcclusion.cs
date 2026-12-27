namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The rule: a thing is under the pointer only when it is not behind the ground there. In the original the people and the
    /// objects are drawn after the terrain with depth, and the pick takes the sprite drawn last that holds the pointer, so a
    /// person the land covers is never drawn there and never picked. Ours picks from rectangles, so it compares depths: a hit
    /// deeper than the terrain under the pointer plus <see cref="MarginCells"/> is hidden. The margin keeps people whose feet
    /// (their depth) stand just behind the point of ground under the pointer.
    /// </summary>
    public static class PointerOcclusion
    {
        /// <summary>How far behind the ground under the pointer a hit may still be (cells = Unity units).</summary>
        public const float MarginCells = 2f;

        /// <summary>The deepest a hit may be when the ground under the pointer is at <paramref name="groundDepth"/>.</summary>
        public static float MaxDepth(bool hasGround, float groundDepth) =>
            hasGround ? groundDepth + MarginCells : float.PositiveInfinity;

        /// <summary>True when something at <paramref name="depth"/> is behind the ground (at <paramref name="groundDepth"/>).</summary>
        public static bool Hides(float groundDepth, float depth) => depth > groundDepth + MarginCells;
    }
}
