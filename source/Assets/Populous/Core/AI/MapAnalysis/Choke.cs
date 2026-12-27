using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>A narrow land passage between two open areas (components) of one land mass.</summary>
    public readonly struct Choke
    {
        /// <summary>A choke.</summary>
        public Choke(int landmass, int componentA, int componentB, WorldCoord centre, int widthCells)
        {
            Landmass = landmass;
            ComponentA = componentA;
            ComponentB = componentB;
            Centre = centre;
            WidthCells = widthCells;
        }

        /// <summary>Its land mass.</summary>
        public int Landmass { get; }

        /// <summary>One open area it joins (the smaller id).</summary>
        public int ComponentA { get; }

        /// <summary>The other open area.</summary>
        public int ComponentB { get; }

        /// <summary>Its narrowest point.</summary>
        public WorldCoord Centre { get; }

        /// <summary>Width there, in cells.</summary>
        public int WidthCells { get; }
    }
}
