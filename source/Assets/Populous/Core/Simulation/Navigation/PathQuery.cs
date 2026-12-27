namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// One route request on one layer. Usable nodes are the layer's (<see cref="NavGrid.IsUsable"/>). A bounds cluster
    /// (≥ 0) keeps the search inside that block and its eight neighbours (hierarchical legs, F7.5). With
    /// <see cref="Approach"/>, nodes that have the medium but not the hull clearance are usable within the planner's
    /// approach radius of the goal (vessels mooring at a shore, plan F7, D14).
    /// </summary>
    public readonly struct PathQuery
    {
        /// <summary>A query.</summary>
        public PathQuery(int startNode, int goalNode, int maxExpansions, int boundsCluster = -1, bool approach = false)
        {
            StartNode = startNode;
            GoalNode = goalNode;
            MaxExpansions = maxExpansions;
            BoundsCluster = boundsCluster;
            Approach = approach;
        }

        /// <summary>Where the route starts.</summary>
        public int StartNode { get; }

        /// <summary>Where the route should end.</summary>
        public int GoalNode { get; }

        /// <summary>Most nodes the search may scan (a jump counts every node it scans).</summary>
        public int MaxExpansions { get; }

        /// <summary>Block the search stays around, or −1 for the whole map.</summary>
        public int BoundsCluster { get; }

        /// <summary>True for a shore approach: the hull clearance is lifted near the goal.</summary>
        public bool Approach { get; }
    }
}
