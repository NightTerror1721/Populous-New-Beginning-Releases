namespace Populous.Simulation.Tribes
{
    /// <summary>A site pillar's state (in the original: 1 rising, 0 standing, 2 sinking).</summary>
    public enum SitePillarState : byte
    {
        /// <summary>No pillar in the slot.</summary>
        None = 0,

        /// <summary>Coming up out of the ground.</summary>
        Rising = 1,

        /// <summary>Standing on the ground.</summary>
        Standing = 2,

        /// <summary>Going down into the ground; removed at the bottom.</summary>
        Sinking = 3,
    }
}
