using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Spells
{
    /// <summary>How a tribe has a spell (plan F10.9, D25).</summary>
    public enum SpellAvailability : byte
    {
        /// <summary>Not available: only bonus charges can cast it.</summary>
        None = 0,

        /// <summary>Available for this level.</summary>
        ThisLevel = 1,

        /// <summary>Available, and kept for the campaign's next levels (Q19).</summary>
        Campaign = 2,
    }
}
