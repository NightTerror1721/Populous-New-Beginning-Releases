using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>How a spell picks its target (plan F10.1).</summary>
    public enum SpellTargeting : byte
    {
        /// <summary>Any point of the map.</summary>
        Point = 0,

        /// <summary>A point on land.</summary>
        PointOnLand = 1,

        /// <summary>A unit.</summary>
        Unit = 2,

        /// <summary>A building.</summary>
        Building = 3,
    }
}
