namespace Populous.Data.Definitions
{
    /// <summary>
    /// The behaviour family a unit uses. Each value is backed by code (F8, F11), so this is a closed enum, like
    /// <c>EntityKind</c>: a new unit of an existing family is data, a new family is new code plus a new value.
    /// </summary>
    public enum UnitRole : byte
    {
        /// <summary>Worker: builds, gathers wood, fights weakly.</summary>
        Brave = 0,

        /// <summary>Melee fighter.</summary>
        Warrior = 1,

        /// <summary>Converts enemies by preaching.</summary>
        Preacher = 2,

        /// <summary>Disguises and sabotages.</summary>
        Spy = 3,

        /// <summary>Ranged fighter (fire balls).</summary>
        Firewarrior = 4,

        /// <summary>The tribe's spell caster.</summary>
        Shaman = 5,

        /// <summary>Wild person, converted with the Convert spell.</summary>
        Wild = 6,

        /// <summary>Animals and other creatures.</summary>
        Creature = 7,

        /// <summary>The Angel of Death summoned by its spell.</summary>
        AngelOfDeath = 8,
    }
}
