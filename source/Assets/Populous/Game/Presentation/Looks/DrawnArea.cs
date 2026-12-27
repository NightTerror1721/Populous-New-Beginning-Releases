namespace Populous.Presentation.Looks
{
    /// <summary>How far the planet is drawn around the focus (plan F3.22).</summary>
    public enum DrawnArea
    {
        /// <summary>The view preset's disc (the original: 25 cells in the normal view), with a hard edge.</summary>
        PresetDisc = 0,

        /// <summary>Up to the horizon for the tallest peak, with a rim that fades into the sky, so nothing pops in.</summary>
        Horizon = 1,
    }
}
