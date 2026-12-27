using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Events;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>Why a cast is refused.</summary>
    public enum CastRefusal : byte
    {
        /// <summary>Not refused.</summary>
        None = 0,

        /// <summary>No such spell, or disabled.</summary>
        NoSpell = 1,

        /// <summary>Neither a charge, a bonus charge, nor the mana.</summary>
        NoCharge = 2,

        /// <summary>The tribe has no living, free shaman.</summary>
        NoShaman = 3,

        /// <summary>The target does not suit the spell (water for Land bridge…).</summary>
        BadTarget = 4,
    }
}
