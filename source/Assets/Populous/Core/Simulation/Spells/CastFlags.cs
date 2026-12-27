using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>Flags of a cast.</summary>
    [Flags]
    public enum CastFlags : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>The sky shot at once, no shaman (scripts, triggers, cheats).</summary>
        FromSky = 1,

        /// <summary>Nothing is paid (scripts, triggers, cheats).</summary>
        Free = 2,

        /// <summary>
        /// The shaman only walks into range and faces the point, casting nothing (Alt; the original net action 0x6e without bit
        /// 0x80). Without it she casts on arrival (the default).
        /// </summary>
        ApproachOnly = 4,
    }
}
