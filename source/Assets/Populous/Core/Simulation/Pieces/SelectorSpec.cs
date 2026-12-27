using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// "Who is affected" (plan F10, D4): area, kinds, relation to the acting tribe, role and unit lists, required or forbidden
    /// states and statuses, the pick rule and a cap on own-tribe results. Compiled once from content, reused by every piece.
    /// </summary>
    public struct SelectorSpec
    {
        /// <summary>Area shape.</summary>
        public SelectorShape Shape;

        /// <summary>Area centre.</summary>
        public SelectorCentre Centre;

        /// <summary>Cells (square, line, ring) or world units (disc).</summary>
        public int Size;

        /// <summary>Kinds looked at.</summary>
        public EntityKindMask Kinds;

        /// <summary>Owners kept.</summary>
        public RelationMask Relation;

        /// <summary>Unit roles kept (bit per role; 0 = every role).</summary>
        public uint Roles;

        /// <summary>Unit roles removed.</summary>
        public uint NotRoles;

        /// <summary>Unit roles removed from the acting tribe's own units only (the caster's shaman, not the others').</summary>
        public uint NotOwnRoles;

        /// <summary>Pool offset of a list of kept definitions (count first), or −1.</summary>
        public int IncludeList;

        /// <summary>Pool offset of a list of removed definitions, or −1.</summary>
        public int ExcludeList;

        /// <summary>States a unit must all have.</summary>
        public UnitStateMask Require;

        /// <summary>States a unit must not have any of.</summary>
        public UnitStateMask Forbid;

        /// <summary>Status a unit must have (index), or −1.</summary>
        public int RequireStatus;

        /// <summary>Status a unit must not have, or −1.</summary>
        public int ForbidStatus;

        /// <summary>Pick rule.</summary>
        public SelectorPick Pick;

        /// <summary>How many the pick keeps (0 = all).</summary>
        public int Count;

        /// <summary>At most this many of the acting tribe's own (−1 = no cap).</summary>
        public int FriendlyCap;

        /// <summary>Candidates hidden from the acting tribe count too.</summary>
        public bool SeeHidden;

        /// <summary>
        /// Dying units whose death is thrown (<see cref="Data.Definitions.DeathDefinition.Thrown"/>: the electrocuted) count
        /// too: a blast still knocks them about (state 44 included).
        /// </summary>
        public bool ThrownDying;

        /// <summary>
        /// Buildings are those whose footprint holds a selected cell, not those whose own cell is selected.
        /// </summary>
        public bool Footprint;

        /// <summary>
        /// With <see cref="Footprint"/>, a building comes once for every selected cell its footprint holds and once more for
        /// its own cell, as the original's blast meets it (in the original: the building in the cell's list, then the one the
        /// cell is part of).
        /// </summary>
        public bool PerCell;

        /// <summary>
        /// Units also take in the occupants the original keeps standing on the map (in the original: the drum tower's guard on
        /// its attach point, mode 0; trainees where they went in, mode 3), each at its own cell when its building's footprint
        /// holds it (<see cref="Buildings.HutOccupancy.StaysOnTheMap"/>). A hut's occupants are never on the map (mode 0 takes
        /// them off the cell lists). The lightning bolt kills them.
        /// </summary>
        public bool Occupants;
    }
}
