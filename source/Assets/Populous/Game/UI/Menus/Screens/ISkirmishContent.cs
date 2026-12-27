using System;
using System.Collections.Generic;
using Populous.Data.AI;
using Populous.Data.Appearance;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Skirmish;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// What the skirmish screen reads and starts (implemented by the app): the baked content, the setups stored in the player
    /// folder, the map preview and the start of the match. Reads throw <see cref="System.IO.IOException"/> or
    /// <see cref="Populous.Data.Content.ContentFormatException"/> when the content is missing or malformed.
    /// </summary>
    public interface ISkirmishContent
    {
        /// <summary>Ids of the baked levels.</summary>
        IReadOnlyList<string> ListLevels();

        /// <summary>The baked level <paramref name="levelId"/>.</summary>
        LevelDefinition ReadLevel(string levelId);

        /// <summary>The procedural map types.</summary>
        MapTypeCatalog ReadMapTypes();

        /// <summary>The start-possession presets (plan F19.6 §9.3).</summary>
        StartPresets ReadStartPresets();

        /// <summary>The game definitions.</summary>
        GameDefinitions ReadDefinitions();

        /// <summary>The colours manifest.</summary>
        TribeColours ReadTribeColours();

        /// <summary>The tribes' shipped looks.</summary>
        TribesAppearance ReadTribesAppearance();

        /// <summary>The AI characters.</summary>
        AiCharacterCatalog ReadAiCharacters();

        /// <summary>The AI difficulty presets.</summary>
        AiSkillCatalog ReadAiDifficulty();

        /// <summary>Ids of the worlds (terrain looks) a map can draw, in catalogue order (empty without the catalogue).</summary>
        IReadOnlyList<string> WorldIds();

        /// <summary>Path of the setup the last skirmish used, in <paramref name="folder"/>.</summary>
        string LastPath(string folder);

        /// <summary>Path of the preset <paramref name="name"/> in <paramref name="folder"/>.</summary>
        /// <exception cref="ArgumentException"><paramref name="name"/> is not a file name.</exception>
        string PresetPath(string folder, string name);

        /// <summary>Names of the presets in <paramref name="folder"/>.</summary>
        IReadOnlyList<string> ListPresets(string folder);

        /// <summary>The setup stored at <paramref name="path"/>, or null with <paramref name="error"/> (null when there is no file).</summary>
        SkirmishSetup LoadSetup(string path, out string error);

        /// <summary>Stores <paramref name="setup"/> at <paramref name="path"/>.</summary>
        void SaveSetup(SkirmishSetup setup, string path);

        /// <summary>
        /// The map preview of the draft <paramref name="draft"/> returns: <paramref name="seatColour"/> gives a seat's RGB,
        /// <paramref name="press"/> takes a pressed start site, <paramref name="edits"/> counts the draft's changes.
        /// </summary>
        ISkirmishMapPreview CreatePreview(Func<SkirmishDraft> draft, Func<int, uint> seatColour, Action<int> press,
            Func<GameDefinitions> definitions, Func<int> edits);

        /// <summary>
        /// Starts the match of <paramref name="setup"/>; <paramref name="keepAsLast"/> false (a watched match, plan F19.7) leaves
        /// the player's last setup as it was.
        /// </summary>
        void Start(SkirmishSetup setup, bool keepAsLast = true);
    }
}
