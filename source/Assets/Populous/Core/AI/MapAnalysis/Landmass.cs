using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>One walkable land region (an island) as the analysis saw it.</summary>
    public readonly struct Landmass
    {
        /// <summary>A land mass.</summary>
        public Landmass(int nodes, WorldCoord centre, int seaGroup, int coastPoints, int wood)
        {
            Nodes = nodes;
            Centre = centre;
            SeaGroup = seaGroup;
            CoastPoints = coastPoints;
            Wood = wood;
        }

        /// <summary>Walkable navigation nodes (half cells).</summary>
        public int Nodes { get; }

        /// <summary>Mean position (wrap-safe).</summary>
        public WorldCoord Centre { get; }

        /// <summary>Land masses with the same group reach each other by boat (−1: touches no sea a boat can use).</summary>
        public int SeaGroup { get; }

        /// <summary>Coast landing points kept for it.</summary>
        public int CoastPoints { get; }

        /// <summary>Wood on it.</summary>
        public int Wood { get; }
    }
}
