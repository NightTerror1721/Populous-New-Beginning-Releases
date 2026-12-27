namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Where a building is in its life (plan F9, D5): one entity from plan to removal. Level buildings start
    /// <see cref="Active"/>; plans (F9.7) start at <see cref="Plan"/>.
    /// </summary>
    public enum BuildingPhase : byte
    {
        /// <summary>Not set (a free slot).</summary>
        None = 0,

        /// <summary>A plan: only its outline, builders clear and flatten it.</summary>
        Plan = 1,

        /// <summary>Rising by stages as wood comes in (also a hut rebuilding as its next level).</summary>
        Construction = 2,

        /// <summary>Built and working.</summary>
        Active = 3,

        // 4 is unused: dismantling is not a phase but a mode of an active or unfinished building (BuildingData.DismantleMode).

        /// <summary>Counting down to its removal (damage, explode, sink; a dismantled building is removed at once).</summary>
        Collapsing = 5,
    }
}
