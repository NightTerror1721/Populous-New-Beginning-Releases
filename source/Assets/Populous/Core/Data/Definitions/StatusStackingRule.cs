using System;
using System.Collections.Generic;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>How a status that a unit already has is applied again.</summary>
    public enum StatusStackingRule : byte
    {
        /// <summary>The timer restarts (the original).</summary>
        Refresh = 0,

        /// <summary>The new one is ignored.</summary>
        Ignore = 1,

        /// <summary>The old one ends (with its end actions) and the new one starts.</summary>
        Replace = 2,
    }
}
