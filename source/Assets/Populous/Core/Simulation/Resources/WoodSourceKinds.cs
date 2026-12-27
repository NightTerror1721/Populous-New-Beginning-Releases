using System;

namespace Populous.Simulation.Resources
{
    /// <summary>Which wood sources a search accepts (the original's get-wood command flags: tree / pile / both).</summary>
    [Flags]
    public enum WoodSourceKinds : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Trees.</summary>
        Trees = 1,

        /// <summary>Wood piles.</summary>
        Piles = 2,

        /// <summary>Both.</summary>
        Both = Trees | Piles,
    }
}
