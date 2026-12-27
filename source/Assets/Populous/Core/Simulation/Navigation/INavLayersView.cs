using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>The navigation layers, regions and paths, read only (what presentation, UI and the console see of <see cref="NavLayers"/>).</summary>
    public interface INavLayersView
    {
        /// <inheritdoc cref="NavLayers.Rules"/>
        NavigationRules Rules { get; }

        /// <inheritdoc cref="NavLayers.Metrics"/>
        NavMetrics Metrics { get; }

        /// <inheritdoc cref="NavLayers.Graph"/>
        RegionGraph Graph { get; }

        /// <inheritdoc cref="NavLayers.Count"/>
        int Count { get; }

        /// <summary>Layer <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        NavLayer this[int index] { get; }

        /// <inheritdoc cref="NavLayers.StalePathsLastRefresh"/>
        int StalePathsLastRefresh { get; }

        /// <inheritdoc cref="NavLayers.HasPending"/>
        bool HasPending { get; }

        /// <inheritdoc cref="NavLayers.ById"/>
        NavLayer ById(string id);
    }
}
