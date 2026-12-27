using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Which of the candidates are kept.</summary>
    public enum SelectorPick : byte
    {
        /// <summary>All, nearest first.</summary>
        All = 0,

        /// <summary>The <c>count</c> nearest.</summary>
        Nearest = 1,

        /// <summary><c>count</c> at random (deterministic).</summary>
        AtRandom = 2,

        /// <summary>The <c>count</c> farthest.</summary>
        Farthest = 3,
    }
}
