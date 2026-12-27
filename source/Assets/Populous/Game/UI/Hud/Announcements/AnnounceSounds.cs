namespace Populous.UI.Hud.Announcements
{
    /// <summary>The announcements' sounds.</summary>
    public static class AnnounceSounds
    {
        /// <summary>0x71: a spell or mana discovery starts.</summary>
        public const string DiscoveryStart = "original/discovery-start";

        /// <summary>0x72: the sparkles' flight.</summary>
        public const string Flight = "original/discovery-end";

        /// <summary>0xcb: a building discovery starts (with 0xcc).</summary>
        public const string Building = "original/discobldg";

        /// <summary>0xcc: a building discovery starts.</summary>
        public const string BuildingStart = "original/discobldg-start";

        /// <summary>0xcd: the building's faces fly to the button.</summary>
        public const string BuildingEnd = "original/discobldg-end";

        /// <summary>0xce: the building model's spin (until the faces leave).</summary>
        public const string BuildingSpin = "original/discobldg-circ";

        /// <summary>0xd0: the local tribe killed a shaman.</summary>
        public const string ShamanKilled = "original/shamkill-swirl";

        /// <summary>0xd1: the local shaman died.</summary>
        public const string ShamanDied = "original/shamdie-swirl";
    }
}
