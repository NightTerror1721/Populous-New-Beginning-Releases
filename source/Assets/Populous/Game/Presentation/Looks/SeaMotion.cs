namespace Populous.Presentation.Looks
{
    /// <summary>How the sea's swell moves between the original's 12 steps per second (plan F4.11).</summary>
    public enum SeaMotion : byte
    {
        /// <summary>Whole steps, as the original draws it (12 changes per second).</summary>
        Stepped = 0,

        /// <summary>Blended between step n and n + 1 every frame, at the same pace (an improvement: smooth at any frame rate).</summary>
        Smooth = 1,
    }
}
