using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>How a trigger's conditions combine.</summary>
    public enum ConditionMode : byte
    {
        /// <summary>Every condition must hold.</summary>
        All = 0,

        /// <summary>One condition is enough.</summary>
        Any = 1,
    }
}
