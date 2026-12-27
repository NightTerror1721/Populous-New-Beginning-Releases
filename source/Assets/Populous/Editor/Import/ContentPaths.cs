using System.IO;

namespace Populous.Editor.Import
{
    /// <summary>Where our content lives: the JSON sources (committed) and the baked <c>.bjson</c> files (generated).</summary>
    internal static class ContentPaths
    {
        /// <summary>Project-relative folder of the JSON sources.</summary>
        public const string SourceRoot = "Assets/Populous/Content";

        /// <summary>Project-relative folder of the baked files the game loads.</summary>
        public const string BakedRoot = "Assets/StreamingAssets/Content";

        /// <summary>Sub-folder of the levels.</summary>
        public const string LevelsFolder = "Levels";

        /// <summary>Sub-folder of the game definitions.</summary>
        public const string DefinitionsFolder = "Definitions";

        /// <summary>Sub-folder of the appearance manifests (F5.5).</summary>
        public const string AppearanceFolder = "Appearance";

        /// <summary>Folder of the HUD layout (<c>hud.json</c>, F13.3).</summary>
        public const string UiFolder = "Ui";

        /// <summary>Folder of the audio content (<c>sounds.json</c>, <c>audio.json</c>, F14.2).</summary>
        public const string AudioFolder = "Audio";

        /// <summary>Folder of the computer AI data (<c>parameters.json</c>, F15.2).</summary>
        public const string AiFolder = "AI";

        /// <summary>Folder of the procedural map generator's data (<c>map-types.json</c>, plan F19.6).</summary>
        public const string GenerationFolder = "Generation";

        /// <summary>Folder of the spectator director's data (<c>director.json</c>, plan F19.7).</summary>
        public const string SpectatorFolder = "Spectator";

        /// <summary>Name of the tribes appearance manifest (without extension).</summary>
        public const string TribesAppearanceName = "tribes";

        /// <summary>Name of the tribe colours (without extension, plan F19.4).</summary>
        public const string ColoursAppearanceName = "colours";

        /// <summary>Name of the people appearance manifest (without extension).</summary>
        public const string PeopleAppearanceName = "people";

        /// <summary>Name of the models manifest (F5.8).</summary>
        public const string ModelsAppearanceName = "models";

        /// <summary>File name of the game definitions.</summary>
        public const string GameDefinitionsFile = "game.json";

        /// <summary>Extension of a source file.</summary>
        public const string SourceExtension = ".json";

        /// <summary>Extension of a baked file.</summary>
        public const string BakedExtension = ".bjson";

        /// <summary>The level file of <paramref name="levelId"/> under <paramref name="contentRoot"/>.</summary>
        public static string LevelFile(string contentRoot, string levelId) =>
            Path.Combine(contentRoot, LevelsFolder, levelId + SourceExtension);

        /// <summary>The game definitions file under <paramref name="contentRoot"/>.</summary>
        public static string DefinitionsFile(string contentRoot) => Path.Combine(contentRoot, DefinitionsFolder, GameDefinitionsFile);

        /// <summary>An appearance manifest (<c>tribes</c>, <c>people</c>) under <paramref name="contentRoot"/>.</summary>
        public static string AppearanceFile(string contentRoot, string name) =>
            Path.Combine(contentRoot, AppearanceFolder, name + SourceExtension);
    }
}
