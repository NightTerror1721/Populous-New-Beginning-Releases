using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>No fog: every tribe has seen every cell (F8; F13 brings exploration).</summary>
    public sealed class AllExplored : IExploration
    {
        /// <summary>The one instance.</summary>
        public static readonly AllExplored Instance = new AllExplored();

        private AllExplored()
        {
        }

        /// <inheritdoc />
        public bool IsExplored(TribeId tribe, CellCoord cell) => true;
    }
}
