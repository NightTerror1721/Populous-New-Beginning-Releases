using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>Where an effect stands (plan F10.2).</summary>
    public enum EffectAnchor : byte
    {
        /// <summary>At its target point.</summary>
        Target = 0,

        /// <summary>At its origin.</summary>
        Origin = 1,

        /// <summary>On its target entity while it lives.</summary>
        FollowEntity = 2,

        /// <summary>Where its mover piece takes it.</summary>
        Mover = 3,
    }
}
