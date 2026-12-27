using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a unit type may do or suffer in combat (the original's person-type flags). Data names in
    /// <see cref="UnitCombat.FlagNames"/>.
    /// </summary>
    [Flags]
    public enum CombatFlags
    {
        /// <summary>Nothing special.</summary>
        None = 0,

        /// <summary>Never trained in a training building (the shaman).</summary>
        NotTrainable = 1,

        /// <summary>Enemy preachers can convert it.</summary>
        Preachable = 2,

        /// <summary>Never joins a melee fight as a fighter (firewarriors: they shoot instead).</summary>
        JoinFightSpecial = 4,

        /// <summary>Never runs away in a panic (the shaman).</summary>
        NoRunAway = 8,

        /// <summary>Targets only preachers and shamans unless the order is forced (preachers).</summary>
        PreacherOnly = 16,

        /// <summary>Attacks from range with its <see cref="UnitCombat.Shot"/> (firewarriors).</summary>
        Ranged = 32,

        /// <summary>A firewarrior's blast does not push it while it lives (warriors).</summary>
        SteelBoots = 64,

        /// <summary>Ducks when an enemy shot lands near it.</summary>
        Duck = 128,

        /// <summary>A shooter in a vehicle may target it (shamans, firewarriors, angels).</summary>
        SpecialTarget = 256,

        /// <summary>Its shots may target people in vehicles (firewarriors).</summary>
        TargetsInVehicles = 512,

        /// <summary>Preaches where it arrives and when convertible enemies come near (preachers; plan F11.9).</summary>
        Preaches = 1024,

        /// <summary>Can take on another tribe's look, burn and sabotage (spies; plan F11.10, the original type 5 in
        /// <c>Spy_*</c>).</summary>
        Disguises = 2048,

        /// <summary>
        /// Sounds the call to arms from a drum tower (in the original: the tower's first occupant is a warrior, type 3).
        /// </summary>
        CallsToArms = 4096,
    }
}
