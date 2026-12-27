using System;

namespace Populous.Data.Levels
{
    /// <summary>
    /// Level options backed by game code. Written in files as a list of names (<see cref="LevelRuleNames"/>), so new
    /// rules are added without breaking existing files.
    /// </summary>
    [Flags]
    public enum LevelRules : ushort
    {
        /// <summary>No option.</summary>
        None = 0,

        /// <summary>
        /// Exploration, the black fog of war (plan F13.12): land a tribe has never seen is hidden ("fog-of-war", the name older
        /// files and the original levels use).
        /// </summary>
        Exploration = 1,

        /// <summary>The human player's shaman sees the whole map ("human-shaman-sees-all").</summary>
        HumanShamanSeesAll = 2,

        /// <summary>A dead shaman comes back without the reincarnation wait ("no-reincarnation-delay").</summary>
        NoReincarnationDelay = 4,

        /// <summary>Armageddon draws random armies instead of mustering the tribes' own ("armageddon-random-armies", the
        /// original PA 112's option).</summary>
        ArmageddonRandomArmies = 8,

        /// <summary>Line of sight, the grey fog of war (plan F13.12): outside its sight a tribe sees the world as it last saw it ("line-of-sight").</summary>
        LineOfSight = 16,
    }
}
