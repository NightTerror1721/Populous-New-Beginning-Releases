using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>A place round the base where a building can go (design part BuildSpots).</summary>
    public readonly struct BuildSpot
    {
        /// <summary>A spot.</summary>
        public BuildSpot(int building, CellCoord anchor, int score, bool needsLevelling)
        {
            Building = building;
            Anchor = anchor;
            Score = score;
            NeedsLevelling = needsLevelling;
        }

        /// <summary>Building definition index.</summary>
        public int Building { get; }

        /// <summary>Footprint anchor (quarter 0).</summary>
        public CellCoord Anchor { get; }

        /// <summary>Higher is better: near the centre, flat, open (not in a narrow passage), safe.</summary>
        public int Score { get; }

        /// <summary>Too steep now; legal once levelled.</summary>
        public bool NeedsLevelling { get; }
    }
}
