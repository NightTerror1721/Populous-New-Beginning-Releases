namespace Populous.Spectator
{
    /// <summary>What the spectator director is doing (plan F19.7 §3.4).</summary>
    public enum DirectorState
    {
        /// <summary>Switched off (key D): the player drives the camera.</summary>
        Off = 0,

        /// <summary>Nothing worth showing: visiting the tribes' bases in turn.</summary>
        Tour = 1,

        /// <summary>Showing a hotspot.</summary>
        Focus = 2,

        /// <summary>The player moved the camera: waiting for <c>manualIdleMs</c> without input.</summary>
        Manual = 3,
    }
}
