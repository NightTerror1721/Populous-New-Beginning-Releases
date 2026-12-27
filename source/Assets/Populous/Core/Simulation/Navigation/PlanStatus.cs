namespace Populous.Simulation.Navigation
{
    /// <summary>How a search ended.</summary>
    public enum PlanStatus : byte
    {
        /// <summary>A route to the goal.</summary>
        Found = 0,

        /// <summary>A route that does not end at the requested goal (goal replaced by the closest reachable node, or waypoints cut).</summary>
        Partial = 1,

        /// <summary>No usable node of the start's region near the goal.</summary>
        Unreachable = 2,

        /// <summary>No usable node within 2 nodes of the start.</summary>
        StartBlocked = 3,

        /// <summary>The search used its expansions without reaching the goal.</summary>
        BudgetExceeded = 4,
    }
}
