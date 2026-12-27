using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a terrain spell can do for the AI's Terrain manager (plan F15.9b, design module <c>terrain</c>); the `terrain`
    /// list of a spell's `ai` block. File names: <c>bridge</c>, <c>pass</c>, <c>cut</c>, <c>swamp</c>, <c>flatten</c>.
    /// </summary>
    [Flags]
    public enum AiTerrainUses
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Joins two land masses (land bridge).</summary>
        Bridge = 1,

        /// <summary>Opens a foot route through an obstacle (erosion).</summary>
        Pass = 2,

        /// <summary>Splits a land mass at a narrow neck (erosion, earthquake).</summary>
        Cut = 4,

        /// <summary>Traps an approach (swamp).</summary>
        Swamp = 8,

        /// <summary>Makes building land (flatten).</summary>
        Flatten = 16,

        /// <summary>Raises new land out of the sea (volcano): a crossing where no land bridge reaches.</summary>
        Raise = 32,
    }
}
