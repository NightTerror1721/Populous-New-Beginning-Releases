using System;
using System.Collections.Generic;

namespace Populous.Formats.Audio
{
    /// <summary>
    /// The 1.5's names of the sound ids (<c>SND_EVENT_*</c>, the keys of its <c>Sound/sounds.txt</c>), read from the constants
    /// the 1.5 patch registers for Lua, and how the original's ids map onto them. The 1.5 kept the original's numbering up to
    /// 0x87 (<c>SHAM_SHIELD</c>, a slot without samples in the original), inserted <c>SHAM_BLOODLUST</c> / <c>SHAM_TELEPORT</c>
    /// at 0x88 / 0x89, then <c>ESHAM_BLOODLUST</c> / <c>ESHAM_TELEPORT</c> at 0xa0 / 0xa1 and an unnamed 0xa2.
    /// </summary>
    public static class OriginalSoundNames
    {
        /// <summary>Last 1.5 id.</summary>
        public const int Last15 = 0xe9;

        // Index = the 1.5 id; null = no name.
        private static readonly string[] Names15 =
        {
            "NONE", "CHOP_WOOD", "STOMP", "EAT", "SPLASH", "CONVERT",
            "FIRE", "BEAMDOWN", "BEAMUP", "LAND_OOF", "LIFT_WOOD", "DROP_WOOD",
            "CONSTRUCTION", "PUSH", "PUNCH", "SHAMAN_DIE", "DIE", "DROWN",
            "BLDG_EXPLODE", "SHRAPNEL", "BUILD", "LANDSPLIT", "OH", "FOOTSTEP",
            "SHAM_SELECTED", "SHAM_AFFIRM", "SCREAM", "GRUNT", "SPOT_AMBIENT", "LAND_AMB_LOOP",
            "COAST_AMB_LOOP", "HIGH_LAND_AMB_LOOP", "SEA_AMB_LOOP", "SPACE_AMB_LOOP", "GHOST_DIE", "FIGHT_ALARM",
            "BLDG_STAMP", "NOBLDG_STAMP", "BLDG_ROTATE", "SWORD", "BIRTH", "BUILD_BRIDGE",
            "HYPNOTISE", "FLESH_HIT", "W_SPLASH", "CHARGE1", "CHARGE2", "CHARGE3",
            "CHARGE99", "INVIS", "FLESH_OUCH", "PREACH", "WOOD_STRESS", "INVIS_OFF",
            "SET_ALIGHT", "OK1", "OK2", "OK3", "OK99", "OK1_SPY",
            "OK2_SPY", "OK3_SPY", "OK99_SPY", "OK1_PRE", "OK2_PRE", "OK3_PRE",
            "OK99_PRE", "BOW2", "BOW3", "BOW99", "BOW2_SPY", "BOW3_SPY",
            "BOW99_SPY", "BOW2_PRE", "BOW3_PRE", "BOW99_PRE", "BALLOON_BREAK", "BOAT_BREAK",
            "BALLOON_RIDE", "BOAT_RIDE", "SEAGULL_AMBIENT", "ONFIRE", "HEADPRAY", "BLDG_ONFIRE",
            "SPACE_AMB", "ROCK_SPLASH", "BOW_SPY", "BOW_PRE", "BOW", "CMD_MENU_POPUP",
            "CMD_MENU_HILITE", "SELECT_CMD", "ACCEPT_CMD", "DO_CMDS", "BLDG_MENU_POPUP", "BLDG_MENU_SPIN",
            "SELECT_BLDG", "PLACE_BLDG", "SELECT_PEEP", "SNAPSHOT", "GUI_CLICK", "OPT_HILITE",
            "OPT_SELECT", "PORTAL_GLOW", "TREE_GLOW", "BUILDING_GLOW", "CONFIRM", "SHAMAN_RETURN",
            "WAR_LOOP", "PAGETURN", "ZOOMIN", "ZOOMOUT", "DISCOVERY", "DISCOVERY_START",
            "DISCOVERY_END", "SPELL_CLICK", "SHAM_DANCE", "SHAM_BURN", "SHAM_BLAST", "SHAM_LGHTNG",
            "SHAM_WIND", "SHAM_INSECT", "SHAM_INVIS", "SHAM_HYPNO", "SHAM_FSTORM", "SHAM_GHOST",
            "SHAM_ERODE", "SHAM_SWAMP", "SHAM_BRDGE", "SHAM_ANGEL", "SHAM_QUAKE", "SHAM_FLATTEN",
            "SHAM_VOLCANO", "SHAM_CONVERT", "SHAM_WRATH", "SHAM_SHIELD", "SHAM_BLOODLUST", "SHAM_TELEPORT",
            "ESHAMAN_DIE", "ESCREAM", "ESHAM_DANCE", "ESHAM_BURN", "ESHAM_BLAST", "ESHAM_LGHTNG",
            "ESHAM_WIND", "ESHAM_INSECT", "ESHAM_INVIS", "ESHAM_HYPNO", "ESHAM_FSTORM", "ESHAM_GHOST",
            "ESHAM_ERODE", "ESHAM_SWAMP", "ESHAM_BRDGE", "ESHAM_ANGEL", "ESHAM_QUAKE", "ESHAM_FLATTEN",
            "ESHAM_VOLCANO", "ESHAM_CONVERT", "ESHAM_WRATH", "ESHAM_SHIELD", "ESHAM_BLOODLUST", "ESHAM_TELEPORT",
            null, "REIN_BUILD", "REIN_ROCK", "SP_DANCE", "SP_BLAST", "SP_LIGHTNING",
            "SP_WHIRLWIND", "SP_INSECT", "SP_INVIS", "SP_HYPNO", "SP_FIRESTORM", "SP_GHOST",
            "SP_ERODE", "SP_SWAMP", "SP_LND_BRDGE", "SP_ANGEL", "SP_QUAKE", "SP_FLATTEN",
            "SP_VOLC_START", "SP_VOLC_RISE", "SP_WRATH", "EXPLOSION_1", "SKY_FIRE", "CONVERT_WILDMAN",
            "VOLCANO_FIRE", "FIRE_HIT", "SHOT_STANDARD", "SHOT_STANDARD_2", "SHOT_FIREBALL", "SHOT_LIGHTNING",
            "SHOT_S_WARRIOR", "SHOT_VOLCANO", "ENEMY_PREACH", "WM_EAT2", "WM_DRINK2", "GUARD_POST",
            "STONE_HEAD", "SPOT_AMBIENT2", "SHIELD", "INTO_AIR", "ROCK_SINK", "SPOT_AMBIENT3",
            "HELLLAND_AMB_LOOP", "HELLCOAST_AMB_LOOP", "HELLHIGH_LAND_AMB_LOOP", "HELLSEA_AMB_LOOP", "DISCOBLDG", "DISCOBLDG_START",
            "DISCOBLDG_END", "DISCOBLDG_CIRC", "TWEETS", "SHAMKILL_SWIRL", "SHAMDIE_SWIRL", "INTO_WWIND",
            "PLANET_WOOSH", "BRANCH_BREAK", "ICESEA_AMB_LOOP", "PLACE_AIRSHIP_HUT", "PLACE_BOAT_HUT", "ANGEL_APPEAR",
            "ANGEL_FALL", "ANGEL_LAND", "ANGEL_WINGFLAP", "ANGEL_BLAST", "BOOKMARK_SET", "BOOKMARK_GOTO",
            "CLICK", "NEWPLAYER", "NOCANDO", "SHAM_NOCANDO", "INFO_DROP", "INFO_BOUNCE",
        };

        // sounds.txt keys that differ from the constant names.
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "DISCOVERY_S", "DISCOVERY_START" }, { "DISCOVERY_E", "DISCOVERY_END" }, { "CONVERT_WILD", "CONVERT_WILDMAN" },
            { "DISCOBLDG_S", "DISCOBLDG_START" }, { "DISCOBLDG_E", "DISCOBLDG_END" }, { "DISCOBLDG_C", "DISCOBLDG_CIRC" },
        };

        /// <summary>The 1.5 ids that the original does not have (the inserted shaman voices).</summary>
        public static readonly int[] Only15 = { 0x88, 0x89, 0xa0, 0xa1 };

        /// <summary>The 1.5 id of the original id <paramref name="popTbId"/>.</summary>
        public static int To15(int popTbId)
        {
            if (popTbId < 0 || popTbId >= OriginalSoundTable.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(popTbId));
            }

            return popTbId <= 0x87 ? popTbId : popTbId <= 0x9d ? popTbId + 2 : popTbId + 5;
        }

        /// <summary>The name of 1.5 id <paramref name="id15"/> (without <c>SND_EVENT_</c>), or null.</summary>
        public static string NameOf15(int id15) => id15 >= 0 && id15 < Names15.Length ? Names15[id15] : null;

        /// <summary>The name of the original id <paramref name="popTbId"/>.</summary>
        public static string NameOf(int popTbId) => NameOf15(To15(popTbId));

        /// <summary>The constant name a <c>sounds.txt</c> key stands for.</summary>
        public static string Canonical(string soundsTxtKey) =>
            soundsTxtKey != null && Aliases.TryGetValue(soundsTxtKey, out string name) ? name : soundsTxtKey;
    }
}
