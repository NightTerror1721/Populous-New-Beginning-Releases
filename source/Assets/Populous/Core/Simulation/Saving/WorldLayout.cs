using Populous.Core.Serialization;

namespace Populous.Simulation.Saving
{
    /// <summary>
    /// The layouts of the world part of a save, oldest first (an older save always loads unless converting it is impossible).
    /// Code that reads a field added in a layout asks <see cref="Of"/> and gives older saves the field's default. To change
    /// what the world saves: add a layout here, make it <see cref="Current"/>, read the old layout too, and add a fixture save
    /// of the new layout (Tests/EditMode/AI/Saving/Fixtures, see SaveFixtureTests).
    /// </summary>
    internal static class WorldLayout
    {
        /// <summary>F17.3 PR C, the first save files (2026-12-14).</summary>
        public const ushort First = 1;

        /// <summary>BuildingData.Repairing (2026-12-16).</summary>
        public const ushort Repairing = 2;

        /// <summary>Scheduled mana's Slow flag and the region graph's shore points (2026-12-17).</summary>
        public const ushort ShorePoints = 3;

        /// <summary>UnitData.NavFailedCell (2026-12-18; written as version 3).</summary>
        public const ushort NavFailedCell = 4;

        /// <summary>UnitData.StallCell and StallTurns (2026-12-18; written as version 3).</summary>
        public const ushort Stall = 5;

        /// <summary>TribeEconomyState.WoodKeep (2026-12-20; written as version 4).</summary>
        public const ushort WoodKeep = 6;

        /// <summary>The ids of every list of definitions, in index order (2026-12-21): content may grow, never reorder.</summary>
        public const ushort ContentIds = 7;

        /// <summary>The Armageddon mode's part (plan F11.5 D13, 2026-12-21): older saves load with the mode off.</summary>
        public const ushort Armageddon = 8;

        /// <summary>The fog of war: explored and for-good masks, sight partners and stamps (plan F13.12, 2026-12-21).</summary>
        public const ushort Visibility = 9;

        /// <summary>What each tribe remembers of the land out of its sight (plan F13.12 PR C, 2026-12-22).</summary>
        public const ushort Memory = 10;

        /// <summary>The level's alliances reach the match (0.1.1, 2026-12-23): older saves hold none and take the level's.</summary>
        public const ushort Alliances = 11;

        /// <summary>The layout this build writes (its version number is the layout from here on).</summary>
        public const ushort Current = Alliances;

        /// <summary>The oldest layout this build converts.</summary>
        public const ushort Oldest = First;

        /// <summary>Version 4 was written before layouts 4 and 5 had numbers: it is layout <see cref="WoodKeep"/>.</summary>
        internal const ushort WrittenWoodKeep = 4;

        /// <summary>The world layout being read (inside the world block), or <see cref="Current"/> for a struct read alone.</summary>
        public static ushort Of(StateReader reader) => reader.LayoutOf("world", Current);
    }
}
