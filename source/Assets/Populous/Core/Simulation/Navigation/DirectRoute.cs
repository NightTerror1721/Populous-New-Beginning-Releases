using Populous.Core.Spatial;

namespace Populous.Simulation.Navigation
{
    /// <summary>Air routes (plan F7, D15): no grid, no search, the shorter wrapped straight line.</summary>
    public static class DirectRoute
    {
        /// <summary>The displacement from <paramref name="from"/> to <paramref name="to"/> the shorter way round the map.</summary>
        public static WorldOffset Delta(in MapMetrics map, WorldCoord from, WorldCoord to) => map.Offset(from, to);
    }
}
