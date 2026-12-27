using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>Plans a route on one layer.</summary>
    public interface IPathPlanner
    {
        /// <summary>Plans <paramref name="query"/>; writes the smoothed waypoints (start excluded, end included).</summary>
        PlanResult Plan(in PathQuery query, Span<int> waypoints);
    }
}
