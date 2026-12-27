namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Why scenery was removed (plan F8, D28), in <c>scenery.removed</c>. Only <see cref="Depleted"/> leaves a regrowth
    /// (the original's dormant tree); a tree drowned or burnt never comes back.
    /// </summary>
    public enum SceneryRemoval : byte
    {
        /// <summary>Its wood was taken or eaten down to 0.</summary>
        Depleted = 0,

        /// <summary>Sank with the land (F10).</summary>
        Sunk = 1,

        /// <summary>Burnt (F10).</summary>
        Burnt = 2,

        /// <summary>Removed otherwise (a wood pile's lifetime, a cheat, a script).</summary>
        Destroyed = 3,

        /// <summary>A worship site that went down into the ground (plan F12.5.4).</summary>
        Lowered = 4,
    }
}
