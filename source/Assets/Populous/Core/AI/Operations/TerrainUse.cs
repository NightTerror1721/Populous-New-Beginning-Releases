namespace Populous.AI.Operations
{
    /// <summary>What a terrain cast is for (plan F15.9b, design module <c>terrain</c>; Lua <c>pop.TerrainUse</c>).</summary>
    public enum TerrainUse : byte
    {
        /// <summary>A land bridge joins two land masses.</summary>
        Bridge = 0,

        /// <summary>Erosion opens a foot route through an obstacle.</summary>
        Pass = 1,

        /// <summary>Erosion or an earthquake splits a land mass.</summary>
        Cut = 2,

        /// <summary>A swamp traps an approach.</summary>
        Swamp = 3,

        /// <summary>Flatten makes building land.</summary>
        Flatten = 4,
    }
}
