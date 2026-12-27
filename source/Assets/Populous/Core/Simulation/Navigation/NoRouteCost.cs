using Populous.Core.Identity;

namespace Populous.Simulation.Navigation
{
    /// <summary>No extra cost anywhere (F7): every tribe shares one cost key.</summary>
    public sealed class NoRouteCost : IRouteCostProvider
    {
        /// <summary>The shared instance.</summary>
        public static NoRouteCost Instance { get; } = new NoRouteCost();

        /// <inheritdoc />
        public int Version => 0;

        /// <inheritdoc />
        public int CostKey(TribeId tribe) => 0;

        /// <inheritdoc />
        public int ExtraCost(TribeId tribe, int fromEntrance, int toEntrance) => 0;
    }
}
