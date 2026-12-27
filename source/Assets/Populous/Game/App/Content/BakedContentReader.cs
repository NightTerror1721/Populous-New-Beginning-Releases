using System;
using System.Collections.Generic;
using System.IO;
using Populous.App.Original;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using UnityEngine;

namespace Populous.App.Content
{
    /// <summary>
    /// Development reader of the baked content in <c>StreamingAssets/Content</c> (the <c>.bjson</c> files the editor
    /// bakes from the JSON sources). Replaced by the content repository in F4/F17.
    /// </summary>
    public static class BakedContentReader
    {
        /// <summary>Folder of the baked levels under the streaming assets.</summary>
        public const string LevelsFolder = "Content/Levels";

        /// <summary>Baked game definitions under the streaming assets.</summary>
        public const string DefinitionsFile = "Content/Definitions/game.bjson";

        /// <summary>Extension of a baked file.</summary>
        public const string BakedExtension = ".bjson";

        /// <summary>Absolute folder of the baked levels.</summary>
        public static string LevelsRoot => Path.Combine(Application.streamingAssetsPath, LevelsFolder);

        /// <summary>Ids of the levels of the source in use (<see cref="GameAssets"/>), sorted (ordinal).</summary>
        public static IReadOnlyList<string> ListLevels() => GameAssets.Current.Content.ListLevels();

        /// <summary>Ids of the levels baked in <paramref name="folder"/>, sorted (ordinal); empty when it does not exist.</summary>
        public static IReadOnlyList<string> ListLevels(string folder)
        {
            var ids = new List<string>();
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.GetFiles(folder, "*" + BakedExtension))
                {
                    ids.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Reads level <paramref name="levelId"/> of the source in use.</summary>
        /// <exception cref="FileNotFoundException">Not baked.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static LevelDefinition ReadLevel(string levelId) => GameAssets.Current.Content.ReadLevel(levelId);

        /// <summary>Reads level <paramref name="levelId"/> baked in <paramref name="folder"/>.</summary>
        public static LevelDefinition ReadLevel(string folder, string levelId)
        {
            if (!LevelDefinition.IsValidId(levelId))
            {
                throw new ArgumentException("invalid level id \"" + levelId + "\"", nameof(levelId));
            }

            byte[] file = File.ReadAllBytes(Path.Combine(folder, levelId + BakedExtension));
            return LevelSerializer.FromBinary(file, ContentTrust.Official);
        }

        /// <summary>Reads the game definitions of the source in use.</summary>
        /// <exception cref="FileNotFoundException">Not baked.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static GameDefinitions ReadDefinitions() => GameAssets.Current.Content.ReadDefinitions();

        /// <summary>Reads the game definitions baked at <paramref name="path"/>.</summary>
        public static GameDefinitions ReadDefinitions(string path) =>
            DefinitionsSerializer.FromBinary(File.ReadAllBytes(path), ContentTrust.Official);

        /// <summary>Folder of the appearance manifests under the streaming assets.</summary>
        public const string AppearanceFolder = "Content/Appearance";

        /// <summary>Name of the tribes manifest (without extension).</summary>
        public const string TribesAppearanceName = "tribes";

        /// <summary>Name of the tribe colours (without extension, plan F19.4).</summary>
        public const string ColoursAppearanceName = "colours";

        /// <summary>Name of the people manifest (without extension).</summary>
        public const string PeopleAppearanceName = "people";

        /// <summary>Name of the models manifest (F5.8).</summary>
        public const string ModelsAppearanceName = "models";

        /// <summary>Absolute folder of the appearance manifests.</summary>
        public static string AppearanceRoot => Path.Combine(Application.streamingAssetsPath, AppearanceFolder);

        /// <summary>Reads the tribes manifest (<c>.bjson</c>, or plain <c>.json</c>: <see cref="ContentFile"/>).</summary>
        /// <exception cref="FileNotFoundException">Neither file exists.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static TribesAppearance ReadTribesAppearance(string folder = null) =>
            ContentFile.Read(folder ?? AppearanceRoot, TribesAppearanceName, ContentTrust.Official,
                (bytes, trust) => AppearanceSerializer.TribesFromBinary(bytes, trust), AppearanceSerializer.TribesFromJson);

        /// <summary>Reads the tribe colours (<c>.bjson</c>, or plain <c>.json</c>: <see cref="ContentFile"/>).</summary>
        /// <exception cref="FileNotFoundException">Neither file exists.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static TribeColours ReadTribeColours(string folder = null) =>
            ContentFile.Read(folder ?? AppearanceRoot, ColoursAppearanceName, ContentTrust.Official,
                (bytes, trust) => TribeColoursSerializer.FromBinary(bytes, trust), TribeColoursSerializer.FromJson);

        /// <summary>Reads the people manifest (<c>.bjson</c>, or plain <c>.json</c>: <see cref="ContentFile"/>).</summary>
        /// <exception cref="FileNotFoundException">Neither file exists.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static PeopleAppearance ReadPeopleAppearance(string folder = null) =>
            ContentFile.Read(folder ?? AppearanceRoot, PeopleAppearanceName, ContentTrust.Official,
                (bytes, trust) => AppearanceSerializer.PeopleFromBinary(bytes, trust), AppearanceSerializer.PeopleFromJson);

        /// <summary>Folder of the HUD layout under the streaming assets (F13.3).</summary>
        public const string UiFolder = "Content/Ui";

        /// <summary>Name of the HUD layout (without extension).</summary>
        public const string HudLayoutName = "hud";

        /// <summary>Reads the HUD layout (<c>.bjson</c>, or plain <c>.json</c>: <see cref="ContentFile"/>).</summary>
        /// <exception cref="FileNotFoundException">Neither file exists.</exception>
        /// <exception cref="ContentFormatException">Malformed.</exception>
        public static Populous.Data.Ui.HudLayout ReadHudLayout(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), HudLayoutName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.HudLayoutSerializer.FromBinary(bytes, trust), (json, trust) => Populous.Data.Ui.HudLayoutSerializer.FromJson(json, trust));

        /// <summary>Name of the scanner settings (F13.5).</summary>
        public const string ScannerSettingsName = "scanner";

        /// <summary>The scanner's settings (<c>Ui/scanner</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Ui.ScannerSettings ReadScannerSettings(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), ScannerSettingsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.ScannerSettingsSerializer.FromBinary(bytes, trust), Populous.Data.Ui.ScannerSettingsSerializer.FromJson);

        /// <summary>Name of the rich texts' named colours (F13.11.6).</summary>
        public const string TextStylesName = "textStyles";

        /// <summary>The rich texts' named colours (<c>Ui/textStyles</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Ui.TextStyles ReadTextStyles(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), TextStylesName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.TextStylesSerializer.FromBinary(bytes, trust), Populous.Data.Ui.TextStylesSerializer.FromJson);

        /// <summary>Name of the message kinds (F13.7).</summary>
        public const string MessageKindsName = "messages";

        /// <summary>The message kinds (<c>Ui/messages</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Ui.MessageKinds ReadMessageKinds(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), MessageKindsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.MessageKindsSerializer.FromBinary(bytes, trust), Populous.Data.Ui.MessageKindsSerializer.FromJson);

        /// <summary>Name of the menu screens (F13.9a).</summary>
        public const string ScreensName = "screens";

        /// <summary>The menu screens (<c>Ui/screens</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Ui.ScreenCatalog ReadScreens(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), ScreensName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.ScreenCatalogSerializer.FromBinary(bytes, trust), Populous.Data.Ui.ScreenCatalogSerializer.FromJson);

        /// <summary>Name of the credits screen's lines.</summary>
        public const string CreditsName = "credits";

        /// <summary>The credits screen's lines (<c>Ui/credits</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Ui.Credits ReadCredits(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, UiFolder), CreditsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Ui.CreditsSerializer.FromBinary(bytes, trust), Populous.Data.Ui.CreditsSerializer.FromJson);

        /// <summary>The models manifest (models, sets, world atlases).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static ModelsAppearance ReadModelsAppearance(string folder = null) =>
            ContentFile.Read(folder ?? AppearanceRoot, ModelsAppearanceName, ContentTrust.Official,
                (bytes, trust) => AppearanceSerializer.ModelsFromBinary(bytes, trust), AppearanceSerializer.ModelsFromJson);

        /// <summary>Folder of the procedural map generator's data under the streaming assets (plan F19.6).</summary>
        public const string GenerationFolder = "Content/Generation";

        /// <summary>Name of the map types and world groups (plan F19.6).</summary>
        public const string MapTypesName = "map-types";

        /// <summary>Reads the map types and world groups of the procedural generator (plan F19.6).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Generation.MapTypeCatalog ReadMapTypes(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, GenerationFolder), MapTypesName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Generation.MapTypeCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.Generation.MapTypeCatalogSerializer.FromJson);

        /// <summary>Name of the skirmish start-possession presets (plan F19.6 §9.3), in the generation folder.</summary>
        public const string StartPresetsName = "start-presets";

        /// <summary>Reads the skirmish start-possession presets (plan F19.6 §9.3).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Skirmish.StartPresets ReadStartPresets(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, GenerationFolder), StartPresetsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Skirmish.StartPresets.FromBinary(bytes, trust), Populous.Data.Skirmish.StartPresets.FromJson);

        /// <summary>Folder of the spectator director's data under the streaming assets (plan F19.7).</summary>
        public const string SpectatorFolder = "Content/Spectator";

        /// <summary>Name of the spectator director's catalog.</summary>
        public const string SpectatorDirectorName = "director";

        /// <summary>Reads the spectator director's catalog (plan F19.7).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Spectator.SpectatorCatalog ReadSpectatorDirector(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, SpectatorFolder), SpectatorDirectorName,
                ContentTrust.Official,
                (bytes, trust) => Populous.Data.Spectator.SpectatorCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.Spectator.SpectatorCatalogSerializer.FromJson);

        /// <summary>Folder of the computer AI data under the streaming assets (F15.2).</summary>
        public const string AiFolder = "Content/AI";

        /// <summary>Name of the AI parameter catalog (F15.2).</summary>
        public const string AiParametersName = "parameters";

        /// <summary>The AI parameter catalog (<c>AI/parameters</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.AI.AiParameterCatalog ReadAiParameters(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AiFolder), AiParametersName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.AI.AiParameterCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.AI.AiParameterCatalogSerializer.FromJson);

        /// <summary>Name of the AI opening templates (F15.6b).</summary>
        public const string AiOpeningsName = "openings";

        /// <summary>Reads the AI opening templates (F15.6b).</summary>
        public static Populous.Data.AI.AiOpeningCatalog ReadAiOpenings(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AiFolder), AiOpeningsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.AI.AiOpeningCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.AI.AiOpeningCatalogSerializer.FromJson);

        /// <summary>Name of the AI characters (F15.11a-2).</summary>
        public const string AiCharactersName = "characters";

        /// <summary>Reads the AI characters (F15.11a-2).</summary>
        public static Populous.Data.AI.AiCharacterCatalog ReadAiCharacters(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AiFolder), AiCharactersName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.AI.AiCharacterCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.AI.AiCharacterCatalogSerializer.FromJson);

        /// <summary>Name of the AI difficulty curves (F15.11a).</summary>
        public const string AiDifficultyName = "difficulty";

        /// <summary>Reads the AI difficulty curves and skill presets (F15.11a).</summary>
        public static Populous.Data.AI.AiSkillCatalog ReadAiDifficulty(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AiFolder), AiDifficultyName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.AI.AiSkillCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.AI.AiSkillCatalogSerializer.FromJson);

        /// <summary>Name of the AI inspector's catalog (parameter groups, modules, explained waits).</summary>
        public const string AiInspectorName = "inspector";

        /// <summary>Reads the AI inspector's catalog.</summary>
        public static Populous.Data.AI.AiInspectorCatalog ReadAiInspector(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AiFolder), AiInspectorName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.AI.AiInspectorCatalogSerializer.FromBinary(bytes, trust),
                Populous.Data.AI.AiInspectorCatalogSerializer.FromJson);

        /// <summary>Folder of the audio content under the streaming assets (F14.2).</summary>
        public const string AudioFolder = "Content/Audio";

        /// <summary>Name of the sound definitions (F14.2).</summary>
        public const string SoundsName = "sounds";

        /// <summary>Name of the audio rules (F14.2).</summary>
        public const string AudioRulesName = "audio";

        /// <summary>Name of the event → sound rules (F14.5).</summary>
        public const string SoundRoutesName = "routes";

        /// <summary>The event → sound rules (<c>Audio/routes</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Audio.SoundRouteSet ReadSoundRoutes(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AudioFolder), SoundRoutesName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Audio.SoundRouteSetSerializer.FromBinary(bytes, trust), Populous.Data.Audio.SoundRouteSetSerializer.FromJson);

        /// <summary>The sound definitions (<c>Audio/sounds</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Audio.SoundSet ReadSounds(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AudioFolder), SoundsName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Audio.SoundSetSerializer.FromBinary(bytes, trust), Populous.Data.Audio.SoundSetSerializer.FromJson);

        /// <summary>The audio rules (<c>Audio/audio</c>).</summary>
        /// <exception cref="System.IO.FileNotFoundException">Neither the baked file nor the JSON exists.</exception>
        public static Populous.Data.Audio.AudioRules ReadAudioRules(string folder = null) =>
            ContentFile.Read(folder ?? Path.Combine(Application.streamingAssetsPath, AudioFolder), AudioRulesName, ContentTrust.Official,
                (bytes, trust) => Populous.Data.Audio.AudioRulesSerializer.FromBinary(bytes, trust), Populous.Data.Audio.AudioRulesSerializer.FromJson);
    }
}
