namespace Populous.Data.Appearance
{
    /// <summary>Where an entity's animated flame faces start their cycle (presentation only, plan F6.9).</summary>
    public enum ModelFlamePhase
    {
        /// <summary>Every entity on the same frame, moving one a game turn (the buildings, JSON "shared").</summary>
        Shared = 0,

        /// <summary>
        /// Each entity from its own frame, picked from its id, so two fires side by side flicker out of step (the original's
        /// fire scenery; JSON "per-entity").
        /// </summary>
        PerEntity = 1,
    }
}
