using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a unit or spell can hurt (plan F15.3). File names: <c>units</c>, <c>buildings</c>, <c>shaman</c>, <c>terrain</c>.
    /// </summary>
    [Flags]
    public enum AiTargetKinds : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,
        /// <summary>People.</summary>
        Units = 1,
        /// <summary>Buildings.</summary>
        Buildings = 2,
        /// <summary>The shaman in particular.</summary>
        Shaman = 4,
        /// <summary>The land itself.</summary>
        Terrain = 8,
    }
}
