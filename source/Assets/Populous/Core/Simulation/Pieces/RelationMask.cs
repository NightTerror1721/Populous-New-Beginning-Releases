using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Owner of a candidate relative to the acting tribe.</summary>
    [Flags]
    public enum RelationMask : byte
    {
        /// <summary>The acting tribe.</summary>
        Own = 1,

        /// <summary>Another tribe, not allied.</summary>
        Enemy = 2,

        /// <summary>No tribe.</summary>
        Neutral = 4,

        /// <summary>Wild people (neutral units of the wild role).</summary>
        Wild = 8,

        /// <summary>An allied tribe.</summary>
        Ally = 16,

        /// <summary>Anyone.</summary>
        Any = 31,
    }
}
