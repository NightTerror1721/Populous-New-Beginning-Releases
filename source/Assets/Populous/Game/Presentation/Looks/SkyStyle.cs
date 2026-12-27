namespace Populous.Presentation.Looks
{
    /// <summary>How the sky is drawn.</summary>
    public enum SkyStyle
    {
        /// <summary>The world's palette sky image (the software renderer).</summary>
        Palette = 0,

        /// <summary>The world's three true-colour layers, falling back to the palette sky without them (the hardware renderer).</summary>
        Layers = 1,
    }
}
