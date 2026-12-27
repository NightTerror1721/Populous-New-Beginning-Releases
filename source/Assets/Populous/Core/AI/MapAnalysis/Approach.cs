using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>How an enemy can come at the base: the way (foot, boat, air) and where it enters.</summary>
    public readonly struct Approach
    {
        /// <summary>An approach.</summary>
        public Approach(TribeId enemy, MoveDomain domain, WorldCoord entry, int choke, int distanceCells)
        {
            Enemy = enemy;
            Domain = domain;
            Entry = entry;
            Choke = choke;
            DistanceCells = distanceCells;
        }

        /// <summary>The enemy tribe.</summary>
        public TribeId Enemy { get; }

        /// <summary>How it comes.</summary>
        public MoveDomain Domain { get; }

        /// <summary>
        /// Where it enters the base's open area: the last choke on foot, the landing point by boat, a point on the way from its
        /// base when the land is open or by air.
        /// </summary>
        public WorldCoord Entry { get; }

        /// <summary>The choke it comes through (−1: none).</summary>
        public int Choke { get; }

        /// <summary>Straight distance from its base to ours, in cells.</summary>
        public int DistanceCells { get; }
    }
}
