using System;

namespace Populous.Formats.Levels
{
    /// <summary>Level flags of the original header (byte +98), with the values Script4 names <c>LEVEL_FLAGS_*</c>.</summary>
    [Flags]
    public enum OriginalLevelFlags : byte
    {
        /// <summary>No flag.</summary>
        None = 0,

        /// <summary>LEVEL_FLAGS_USE_FOG: the level uses fog of war.</summary>
        UseFog = 1,

        /// <summary>LEVEL_FLAGS_HUMAN_SHAMAN_OMNI: the human player's shaman sees the whole map.</summary>
        HumanShamanOmniscient = 2,

        /// <summary>LEVEL_FLAGS_LEVEL_EDIT: editor-only flag.</summary>
        LevelEdit = 8,

        /// <summary>LEVEL_FLAGS_NO_GUEST: multiplayer, no guest players.</summary>
        NoGuest = 16,

        /// <summary>LEVEL_NO_REINCARNATE_TIME: a dead shaman reincarnates without waiting.</summary>
        NoReincarnateTime = 32,
    }
}
