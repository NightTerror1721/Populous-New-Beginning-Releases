using Populous.Core.Identity;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Extra cost of an edge of the abstract graph (portal to portal) for a tribe on one layer (plan F7, D10). Costs
    /// live only on portal edges, so JPS stays on a uniform grid and the heuristic stays admissible. Later: danger
    /// (F11), territory (F9), crowding, AI (F16). Paths are shared only between requests with the same cost key.
    /// </summary>
    public interface IRouteCostProvider
    {
        /// <summary>Requests with the same key see the same costs (and may share paths).</summary>
        int CostKey(TribeId tribe);

        /// <summary>Extra cost (≥ 0) of the abstract edge between two entrances.</summary>
        int ExtraCost(TribeId tribe, int fromEntrance, int toEntrance);

        /// <summary>Grows when any cost changes.</summary>
        int Version { get; }
    }
}
