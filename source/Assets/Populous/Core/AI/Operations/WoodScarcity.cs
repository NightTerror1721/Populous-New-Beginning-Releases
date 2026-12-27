namespace Populous.AI.Operations
{
    /// <summary>How much wood the tribe can reach (design module <c>wood</c>, part Scarcity).</summary>
    public enum WoodScarcity : byte
    {
        /// <summary>Between <c>scarceTrees</c> and <c>abundantTrees</c> trees in reach.</summary>
        Normal = 0,

        /// <summary>More than <c>abundantTrees</c> trees in reach.</summary>
        Abundant = 1,

        /// <summary>Fewer than <c>scarceTrees</c>: keep one more unit per tree.</summary>
        Scarce = 2,

        /// <summary>No tree in reach: no reserve, live on what is left.</summary>
        Depleted = 3,
    }
}
