using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Which point the selector is centred on.</summary>
    public enum SelectorCentre : byte
    {
        /// <summary>The effect's target point.</summary>
        Target = 0,

        /// <summary>Where the effect stands.</summary>
        Self = 1,

        /// <summary>The effect's origin.</summary>
        Origin = 2,

        /// <summary>The target entity's position.</summary>
        TargetEntity = 3,

        /// <summary>The centre of the target's cell (in the original: the status spells and hypnotism snap there).</summary>
        TargetCell = 4,
    }
}
