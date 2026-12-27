using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>A terrain option (design module mapanalysis, LinkFinder): where to cast, at what, and what it joins or cuts.</summary>
    public readonly struct TerrainLink
    {
        /// <summary>A link.</summary>
        public TerrainLink(TerrainLinkKind kind, int from, int to, WorldCoord cast, WorldCoord target, int gapCells, bool needsTower, int choke)
        {
            Kind = kind;
            From = from;
            To = to;
            Cast = cast;
            Target = target;
            GapCells = gapCells;
            NeedsTower = needsTower;
            Choke = choke;
        }

        /// <summary>What it is.</summary>
        public TerrainLinkKind Kind { get; }

        /// <summary>The land mass the caster stands on.</summary>
        public int From { get; }

        /// <summary>The land mass it reaches (a neck: the same one).</summary>
        public int To { get; }

        /// <summary>Where the caster stands (a neck: the choke).</summary>
        public WorldCoord Cast { get; }

        /// <summary>Where the spell lands (a neck: the choke).</summary>
        public WorldCoord Target { get; }

        /// <summary>Water to cross (bridge) or width (neck), in cells.</summary>
        public int GapCells { get; }

        /// <summary>Only in reach from a tower (range bonus).</summary>
        public bool NeedsTower { get; }

        /// <summary>The choke a neck is (−1 for a bridge).</summary>
        public int Choke { get; }
    }
}
