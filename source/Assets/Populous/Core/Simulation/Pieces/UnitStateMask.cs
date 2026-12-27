using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>States of a unit a selector may require or forbid.</summary>
    [Flags]
    public enum UnitStateMask : ushort
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Inside a building or vehicle.</summary>
        Inside = 1,

        /// <summary>Dying.</summary>
        Dying = 2,

        /// <summary>Above the ground (pushed, lifted, flying).</summary>
        Airborne = 4,

        /// <summary>Has a ghost status.</summary>
        Ghost = 8,

        /// <summary>Has a status hiding it from other tribes.</summary>
        Hidden = 16,

        /// <summary>Is its tribe's shaman.</summary>
        Shaman = 32,

        /// <summary>Has a status that changed its owner (hypnotised).</summary>
        Hypnotised = 64,

        /// <summary>
        /// Carried by something (a whirlwind's spiral, <see cref="ICarryQuery"/>). A carried unit is <see cref="Airborne"/>
        /// too.
        /// </summary>
        Carried = 128,

        /// <summary>Running away (<c>FleeActivity</c>; the original's RUN_AWAY state 26).</summary>
        Fleeing = 256,

        /// <summary>Inside a building (not a vehicle): the part of <see cref="Inside"/> a hazard cannot reach.</summary>
        InBuilding = 512,

        /// <summary>Listening to a preacher (<c>ListenActivity</c>; the original's BEING_PREACHED state 23).</summary>
        Listening = 1024,
    }
}
