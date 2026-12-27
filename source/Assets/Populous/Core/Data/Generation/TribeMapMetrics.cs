namespace Populous.Data.Generation
{
    /// <summary>What a seat gets from the map (plan F19.6 §3.9).</summary>
    public readonly struct TribeMapMetrics
    {
        /// <summary>A seat's metrics.</summary>
        public TribeMapMetrics(int territory, int buildable, int trees, int wild, int rivalSteps, int terrainIndex, bool seaAccess)
        {
            Territory = territory;
            Buildable = buildable;
            Trees = trees;
            Wild = wild;
            RivalSteps = rivalSteps;
            TerrainIndex = terrainIndex;
            SeaAccess = seaAccess;
        }

        /// <summary>Walkable cells it reaches first.</summary>
        public int Territory { get; }

        /// <summary>Flat land cells (slope ≤ 160) within 16 cells.</summary>
        public int Buildable { get; }

        /// <summary>Trees within 14 cells.</summary>
        public int Trees { get; }

        /// <summary>Wild people within 24 cells.</summary>
        public int Wild { get; }

        /// <summary>Walking steps to the nearest rival, −1 when no rival is reachable on foot.</summary>
        public int RivalSteps { get; }

        /// <summary>Territory, buildable, trees and wild relative to the average seat, ×25 each (100 = average).</summary>
        public int TerrainIndex { get; }

        /// <summary>Water within 16 cells.</summary>
        public bool SeaAccess { get; }
    }
}
