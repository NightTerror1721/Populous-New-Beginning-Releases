namespace Populous.Simulation.Navigation
{
    /// <summary>What a search returned: its status, the node it ended at, the work it did and the waypoints it wrote.</summary>
    public readonly struct PlanResult
    {
        /// <summary>A result.</summary>
        public PlanResult(PlanStatus status, int endNode, int expansions, int waypointCount, int cost = 0, bool hasUnrefinedLegs = false)
        {
            HasUnrefinedLegs = hasUnrefinedLegs;
            Status = status;
            EndNode = endNode;
            Expansions = expansions;
            WaypointCount = waypointCount;
            Cost = cost;
        }

        /// <summary>How the search ended.</summary>
        public PlanStatus Status { get; }

        /// <summary>The node the route ends at (−1 when there is no route).</summary>
        public int EndNode { get; }

        /// <summary>Nodes scanned.</summary>
        public int Expansions { get; }

        /// <summary>Waypoints written (start excluded, end included).</summary>
        public int WaypointCount { get; }

        /// <summary>Grid cost of the route before smoothing (10 straight, 14 diagonal).</summary>
        public int Cost { get; }

        /// <summary>
        /// True when a hierarchical route was refined only for its first legs: <see cref="EndNode"/> is where the refined
        /// part ends and the mover asks again from there (plan F7.5, lazy refinement).
        /// </summary>
        public bool HasUnrefinedLegs { get; }

        /// <summary>True for <see cref="PlanStatus.Found"/> and <see cref="PlanStatus.Partial"/>.</summary>
        public bool HasRoute => Status == PlanStatus.Found || Status == PlanStatus.Partial;
    }
}
