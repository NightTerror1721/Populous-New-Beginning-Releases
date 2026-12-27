using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>Who owns what a trigger spawns from its linked templates.</summary>
    public enum LinkOwner : byte
    {
        /// <summary>The template's owner.</summary>
        Template = 0,

        /// <summary>The tribe that fired the trigger.</summary>
        FiringTribe = 1,
    }
}
