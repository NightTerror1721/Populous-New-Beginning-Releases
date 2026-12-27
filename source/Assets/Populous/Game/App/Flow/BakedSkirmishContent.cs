using System;
using System.Collections.Generic;
using Populous.App.Content;
using Populous.App.Original;
using Populous.App.Settings;
using Populous.Data.AI;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Skirmish;
using Populous.UI.Menus;
using Populous.UI.Menus.Screens;

namespace Populous.App.Flow
{
    /// <summary>
    /// The skirmish screen's content: the baked content (<see cref="BakedContentReader"/>), the player's setups
    /// (<see cref="SkirmishStore"/>), the world catalogue, the map preview (<see cref="SkirmishPreview"/>) and
    /// <see cref="GameFlow.StartSkirmish"/>. A malformed binary file is reported as a <see cref="ContentFormatException"/>.
    /// </summary>
    public sealed class BakedSkirmishContent : ISkirmishContent
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> ListLevels() => BakedContentReader.ListLevels();

        /// <inheritdoc/>
        public LevelDefinition ReadLevel(string levelId) => Read(levelId, () => BakedContentReader.ReadLevel(levelId));

        /// <inheritdoc/>
        public MapTypeCatalog ReadMapTypes() => Read("map types", () => BakedContentReader.ReadMapTypes());

        /// <inheritdoc/>
        public StartPresets ReadStartPresets() => Read("start presets", () => BakedContentReader.ReadStartPresets());

        /// <inheritdoc/>
        public GameDefinitions ReadDefinitions() => Read("definitions", () => BakedContentReader.ReadDefinitions());

        /// <inheritdoc/>
        public TribeColours ReadTribeColours() => Read("tribe colours", () => BakedContentReader.ReadTribeColours());

        /// <inheritdoc/>
        public TribesAppearance ReadTribesAppearance() => Read("tribes appearance", () => BakedContentReader.ReadTribesAppearance());

        /// <inheritdoc/>
        public AiCharacterCatalog ReadAiCharacters() => Read("AI characters", () => BakedContentReader.ReadAiCharacters());

        /// <inheritdoc/>
        public AiSkillCatalog ReadAiDifficulty() => Read("AI difficulty", () => BakedContentReader.ReadAiDifficulty());

        /// <inheritdoc/>
        public IReadOnlyList<string> WorldIds()
        {
            var ids = new List<string>();
            Populous.Presentation.Worlds.WorldCatalog worlds = GameAssets.Current.Worlds(null);
            for (int i = 0; worlds != null && i < worlds.Worlds.Count; i++)
            {
                ids.Add(worlds.Worlds[i] != null ? worlds.Worlds[i].Id : null);
            }

            return ids;
        }

        /// <inheritdoc/>
        public string LastPath(string folder) => SkirmishStore.LastPath(folder);

        /// <inheritdoc/>
        public string PresetPath(string folder, string name) => SkirmishStore.PresetPath(folder, name);

        /// <inheritdoc/>
        public IReadOnlyList<string> ListPresets(string folder) => SkirmishStore.ListPresets(folder);

        /// <inheritdoc/>
        public SkirmishSetup LoadSetup(string path, out string error) => SkirmishStore.Load(path, out error);

        /// <inheritdoc/>
        public void SaveSetup(SkirmishSetup setup, string path) => SkirmishStore.Save(setup, path);

        /// <inheritdoc/>
        public ISkirmishMapPreview CreatePreview(Func<SkirmishDraft> draft, Func<int, uint> seatColour, Action<int> press,
            Func<GameDefinitions> definitions, Func<int> edits) => new SkirmishPreview(draft, seatColour, press, definitions, edits);

        /// <inheritdoc/>
        public void Start(SkirmishSetup setup, bool keepAsLast = true) => GameFlow.StartSkirmish(setup, keepAsLast);

        // A malformed baked binary file (BinJson2) as the content error the screen expects.
        private static T Read<T>(string what, Func<T> read)
        {
            try
            {
                return read();
            }
            catch (BinJson2.BJFormatException e)
            {
                throw new ContentFormatException(what, e.Message, e);
            }
        }
    }
}
