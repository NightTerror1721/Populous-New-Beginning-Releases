namespace Populous.UI.Text
{
    /// <summary>
    /// The mouse buttons drawn inside texts (the original font's <c>{}</c> and <c>|}</c>): TMP sprite tags of the HUD's sprite
    /// asset, named <see cref="Left"/> and <see cref="Right"/>.
    /// </summary>
    public static class MouseGlyphs
    {
        /// <summary>Sprite name of the left button.</summary>
        public const string Left = "mouse-left";

        /// <summary>Sprite name of the right button.</summary>
        public const string Right = "mouse-right";

        /// <summary>The tag of the left button.</summary>
        public const string LeftTag = "<sprite name=\"" + Left + "\">";

        /// <summary>The tag of the right button.</summary>
        public const string RightTag = "<sprite name=\"" + Right + "\">";
    }
}
