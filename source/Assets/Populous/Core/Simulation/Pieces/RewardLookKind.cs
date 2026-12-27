using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>Icon set of a reward.</summary>
    public enum RewardLookKind : byte
    {
        /// <summary>A spell icon.</summary>
        Spell = 0,

        /// <summary>A building icon.</summary>
        Building = 1,

        /// <summary>The mana icon.</summary>
        Mana = 2,

        /// <summary>A script-defined look.</summary>
        Script = 3,
    }
}
