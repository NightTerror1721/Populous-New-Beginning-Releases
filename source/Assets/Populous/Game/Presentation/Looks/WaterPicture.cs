namespace Populous.Presentation.Looks
{
    /// <summary>The picture on open-sea cells.</summary>
    public enum WaterPicture
    {
        /// <summary>Regenerated every water step, so it scrolls (the 1998 game's routine; no look uses it now).</summary>
        Animated = 0,

        /// <summary>Generated once when the level loads (the 1.5, in both its renderers).</summary>
        StaticAtLoad = 1,
    }
}
