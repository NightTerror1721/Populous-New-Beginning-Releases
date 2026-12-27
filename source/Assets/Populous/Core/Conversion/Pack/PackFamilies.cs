namespace Populous.Conversion.Pack
{
    /// <summary>Ids of the pack's families. They name its files: never change one.</summary>
    public static class PackFamilies
    {
        /// <summary>Units' sheets and shade masks.</summary>
        public const string People = "people";

        /// <summary>Buildings, scenery and vehicles: meshes and atlases.</summary>
        public const string Models = "models";

        /// <summary>The 36 worlds' palettes, tables and skies.</summary>
        public const string Worlds = "worlds";

        /// <summary>Sprites of spells, fires and smoke, and their manifest.</summary>
        public const string Effects = "effects";

        /// <summary>HUD, menus, cursors, icons and the tooltips' texts.</summary>
        public const string Interface = "interface";

        /// <summary>Glyph sheets and colours of the menus' fonts.</summary>
        public const string Fonts = "fonts";

        /// <summary>Sounds and the drums of the music.</summary>
        public const string Audio = "audio";

        /// <summary>Campaign and multiplayer maps, and the definitions with the original's geometry.</summary>
        public const string Levels = "levels";

        /// <summary>The original's strings, by language.</summary>
        public const string Texts = "texts";

        /// <summary>The long piece of music <paramref name="index"/>, one per family.</summary>
        public static string Drone(int index) => "music-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The video <paramref name="name"/> (<see cref="Populous.Conversion.Video.VideoConverter"/>), one per family.</summary>
        public static string Video(string name) => "video-" + name;
    }
}
