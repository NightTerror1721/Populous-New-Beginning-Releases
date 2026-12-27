using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>A group of one resource on neighbouring coarse cells of one land mass.</summary>
    public readonly struct ResourceCluster
    {
        /// <summary>A cluster.</summary>
        public ResourceCluster(ResourceKind kind, WorldCoord centre, int amount, int cells, int landmass)
        {
            Kind = kind;
            Centre = centre;
            Amount = amount;
            Cells = cells;
            Landmass = landmass;
        }

        /// <summary>What it holds.</summary>
        public ResourceKind Kind { get; }

        /// <summary>Amount-weighted centre (wrap-safe).</summary>
        public WorldCoord Centre { get; }

        /// <summary>Wood, people or sites.</summary>
        public int Amount { get; }

        /// <summary>Coarse cells it covers.</summary>
        public int Cells { get; }

        /// <summary>Its land mass (−1 when on no land).</summary>
        public int Landmass { get; }
    }
}
