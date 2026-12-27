using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>Says which nodes a medium can use (plan F7, D2). One per medium; a new medium is one more classifier.</summary>
    public interface INodeClassifier
    {
        /// <summary>Flags of <paramref name="node"/> for this medium.</summary>
        NavNodeFlags Classify(MapGrid map, in NavMetrics metrics, int node);
    }
}
