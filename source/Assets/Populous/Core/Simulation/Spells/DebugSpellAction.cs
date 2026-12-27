using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>What a spell cheat does.</summary>
    public enum DebugSpellAction : byte
    {
        /// <summary>The spell becomes available for this level.</summary>
        Grant = 0,

        /// <summary>Every available spell gets its full charges.</summary>
        Fill = 1,

        /// <summary>Bonus charges of the spell.</summary>
        Bonus = 2,

        /// <summary>The spell is taken away: not available, no charges, no progress, no bonus charges.</summary>
        Revoke = 3,

        /// <summary>Every spell is taken away (<see cref="Revoke"/> for each).</summary>
        RevokeAll = 4,
    }
}
