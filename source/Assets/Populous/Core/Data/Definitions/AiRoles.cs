using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a unit, building, spell or vehicle is good for, as the computer AI sees it (plan F15.3, design module
    /// <c>capabilities</c>). File names: <c>economy</c>, <c>housing</c>, <c>training</c>, <c>military</c>, <c>defence</c>,
    /// <c>transport</c>, <c>area-damage</c>, <c>conversion</c>, <c>terrain</c>, <c>utility</c>, <c>worship</c>.
    /// </summary>
    [Flags]
    public enum AiRoles : uint
    {
        /// <summary>Nothing.</summary>
        None = 0,
        /// <summary>Makes mana or wood, or does the tribe's work.</summary>
        Economy = 1,
        /// <summary>Adds housing and births.</summary>
        Housing = 2,
        /// <summary>Trains people into another kind.</summary>
        Training = 4,
        /// <summary>Fights in attacks.</summary>
        Military = 8,
        /// <summary>Defends the base (guards, towers, defensive casts).</summary>
        Defence = 16,
        /// <summary>Carries people across water or cliffs.</summary>
        Transport = 32,
        /// <summary>Hurts everything in an area.</summary>
        AreaDamage = 64,
        /// <summary>Wins people over (preaching, conversion, hypnotism).</summary>
        Conversion = 128,
        /// <summary>Changes the land.</summary>
        Terrain = 256,
        /// <summary>Scouting, buffs and other help.</summary>
        Utility = 512,
        /// <summary>Takes part in worship or is a worship site.</summary>
        Worship = 1024,
    }
}
