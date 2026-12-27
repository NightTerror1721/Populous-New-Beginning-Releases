using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Entity kinds a selector looks at.</summary>
    [Flags]
    public enum EntityKindMask : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Units.</summary>
        Units = 1,

        /// <summary>Buildings.</summary>
        Buildings = 2,

        /// <summary>Scenery.</summary>
        Scenery = 4,

        /// <summary>Vehicles.</summary>
        Vehicles = 8,
    }
}
