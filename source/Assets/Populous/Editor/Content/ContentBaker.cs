using System;
using System.Collections.Generic;
using System.IO;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Editor.Import;

namespace Populous.Editor.Content
{
    /// <summary>
    /// Bakes the committed JSON sources into the binary <c>.bjson</c> files the game loads (plan F2, Q16):
    /// <c>Content/Levels/x.json</c> → <c>StreamingAssets/Content/Levels/x.bjson</c>. Each file is parsed with its own
    /// serializer as <see cref="ContentTrust.Official"/> content, so a broken source fails the bake. The output is
    /// deterministic (same JSON, same bytes). A bake is all or nothing. Pure file work, so tests run it on temporary folders.
    /// </summary>
    internal static class ContentBaker
    {
        /// <summary>
        /// Bakes every source under <paramref name="sourceRoot"/>, then deletes the baked files whose source no longer
        /// exists (a renamed or deleted level must not reach a build). The baked folder holds generated files only.
        /// </summary>
        /// <param name="onlyStale">Skip sources whose baked file is newer (the Play-mode hook).</param>
        /// <returns>The baked files written or deleted; unchanged ones are not listed.</returns>
        /// <exception cref="ContentFormatException">A source is invalid (its file is named); nothing was written.</exception>
        /// <exception cref="InvalidOperationException">A source lies in a folder with no serializer.</exception>
        public static IReadOnlyList<string> BakeAll(string sourceRoot, string bakedRoot, bool onlyStale = false)
        {
            var changed = new List<string>();
            var expected = new HashSet<string>(StringComparer.Ordinal);
            var writer = new ContentFileWriter();
            if (Directory.Exists(sourceRoot))
            {
                string[] sources = Directory.GetFiles(sourceRoot, "*" + ContentPaths.SourceExtension, SearchOption.AllDirectories);
                Array.Sort(sources, StringComparer.Ordinal);
                for (int i = 0; i < sources.Length; i++)
                {
                    string source = sources[i];
                    string relative = source.Substring(sourceRoot.Length).TrimStart('/', '\\');
                    string baked = Path.Combine(bakedRoot, Path.ChangeExtension(relative, ContentPaths.BakedExtension));
                    expected.Add(Path.GetFullPath(baked));
                    if (onlyStale && File.Exists(baked) && File.GetLastWriteTimeUtc(baked) >= File.GetLastWriteTimeUtc(source))
                    {
                        continue;
                    }

                    writer.AddBytes(baked, Bake(FolderOf(relative), File.ReadAllText(source), relative));
                }

                // Unchanged files get a fresh time, so the Play hook does not re-bake them on every Play.
                changed.AddRange(writer.Commit(touchUnchanged: true));
            }

            if (Directory.Exists(bakedRoot))
            {
                string[] bakedFiles = Directory.GetFiles(bakedRoot, "*" + ContentPaths.BakedExtension, SearchOption.AllDirectories);
                Array.Sort(bakedFiles, StringComparer.Ordinal);
                for (int i = 0; i < bakedFiles.Length; i++)
                {
                    string baked = bakedFiles[i];
                    if (expected.Contains(Path.GetFullPath(baked)))
                    {
                        continue;
                    }

                    File.Delete(baked);
                    string meta = baked + ".meta";
                    if (File.Exists(meta))
                    {
                        File.Delete(meta);
                    }

                    changed.Add(baked);
                }
            }

            return changed;
        }

        /// <summary>Parses one source and returns its baked bytes.</summary>
        /// <exception cref="ContentFormatException">The source is invalid.</exception>
        public static byte[] Bake(string folder, string json, string sourceName)
        {
            try
            {
                switch (folder)
                {
                    case ContentPaths.LevelsFolder:
                        return LevelSerializer.ToBinary(LevelSerializer.FromJson(json, ContentTrust.Official));
                    case ContentPaths.DefinitionsFolder:
                        return DefinitionsSerializer.ToBinary(DefinitionsSerializer.FromJson(json, ContentTrust.Official));
                    case ContentPaths.AppearanceFolder:
                        return BakeAppearance(json, sourceName);
                    case ContentPaths.UiFolder:
                        return BakeUi(json, sourceName);
                    case ContentPaths.AudioFolder:
                        return BakeAudio(json, sourceName);
                    case ContentPaths.AiFolder:
                        return BakeAi(json, sourceName);
                    case ContentPaths.GenerationFolder:
                        return BakeGeneration(json, sourceName);
                    case ContentPaths.SpectatorFolder: // F19.7: the director's catalog
                        return Populous.Data.Spectator.SpectatorCatalogSerializer.ToBinary(
                            Populous.Data.Spectator.SpectatorCatalogSerializer.FromJson(json, ContentTrust.Official));
                    default:
                        throw new InvalidOperationException(sourceName + ": no serializer for content folder \"" + folder + "\"");
                }
            }
            catch (ContentFormatException e)
            {
                throw new ContentFormatException(e.Path, sourceName + ": " + e.Message, e);
            }
        }

        // The UI folder: the scanner's settings (F13.5), the message kinds (F13.7), the screens (F13.9a) and the credits by name, every other file is a HUD layout.
        private static byte[] BakeUi(string json, string sourceName)
        {
            switch (Path.GetFileNameWithoutExtension(sourceName))
            {
                case "scanner":
                    return Populous.Data.Ui.ScannerSettingsSerializer.ToBinary(Populous.Data.Ui.ScannerSettingsSerializer.FromJson(json, ContentTrust.Official));
                case "messages": // F13.7
                    return Populous.Data.Ui.MessageKindsSerializer.ToBinary(Populous.Data.Ui.MessageKindsSerializer.FromJson(json, ContentTrust.Official));
                case "textStyles": // F13.11.6
                    return Populous.Data.Ui.TextStylesSerializer.ToBinary(Populous.Data.Ui.TextStylesSerializer.FromJson(json, ContentTrust.Official));
                case "screens": // F13.9a
                    return Populous.Data.Ui.ScreenCatalogSerializer.ToBinary(Populous.Data.Ui.ScreenCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "credits":
                    return Populous.Data.Ui.CreditsSerializer.ToBinary(Populous.Data.Ui.CreditsSerializer.FromJson(json, ContentTrust.Official));
                default:
                    return Populous.Data.Ui.HudLayoutSerializer.ToBinary(Populous.Data.Ui.HudLayoutSerializer.FromJson(json, ContentTrust.Official));
            }
        }

        // The audio folder (F14.2): the sounds and the rules by name.
        private static byte[] BakeAudio(string json, string sourceName)
        {
            switch (Path.GetFileNameWithoutExtension(sourceName))
            {
                case "sounds":
                    return Populous.Data.Audio.SoundSetSerializer.ToBinary(Populous.Data.Audio.SoundSetSerializer.FromJson(json, ContentTrust.Official));
                case "audio":
                    return Populous.Data.Audio.AudioRulesSerializer.ToBinary(Populous.Data.Audio.AudioRulesSerializer.FromJson(json, ContentTrust.Official));
                case "routes":
                    return Populous.Data.Audio.SoundRouteSetSerializer.ToBinary(Populous.Data.Audio.SoundRouteSetSerializer.FromJson(json, ContentTrust.Official));
                default:
                    throw new InvalidOperationException(sourceName + ": no audio content is called \""
                        + Path.GetFileNameWithoutExtension(sourceName) + "\"");
            }
        }

        // The generation folder (F19.6): the map types and world groups.
        private static byte[] BakeGeneration(string json, string sourceName)
        {
            switch (Path.GetFileNameWithoutExtension(sourceName))
            {
                case "map-types":
                    return Populous.Data.Generation.MapTypeCatalogSerializer.ToBinary(
                        Populous.Data.Generation.MapTypeCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "start-presets":
                    return Populous.Data.Skirmish.StartPresets.ToBinary(Populous.Data.Skirmish.StartPresets.FromJson(json, ContentTrust.Official));
                default:
                    throw new InvalidOperationException(sourceName + ": no generation content is called \""
                        + Path.GetFileNameWithoutExtension(sourceName) + "\"");
            }
        }

        // The AI folder (F15.2): the parameter catalog by name; characters, difficulty and goals follow in later tasks.
        private static byte[] BakeAi(string json, string sourceName)
        {
            switch (Path.GetFileNameWithoutExtension(sourceName))
            {
                case "parameters":
                    return Populous.Data.AI.AiParameterCatalogSerializer.ToBinary(
                        Populous.Data.AI.AiParameterCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "openings": // F15.6b
                    return Populous.Data.AI.AiOpeningCatalogSerializer.ToBinary(
                        Populous.Data.AI.AiOpeningCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "characters": // F15.11a-2
                    return Populous.Data.AI.AiCharacterCatalogSerializer.ToBinary(
                        Populous.Data.AI.AiCharacterCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "difficulty": // F15.11a
                    return Populous.Data.AI.AiSkillCatalogSerializer.ToBinary(
                        Populous.Data.AI.AiSkillCatalogSerializer.FromJson(json, ContentTrust.Official));
                case "inspector": // the AI inspector's catalog
                    return Populous.Data.AI.AiInspectorCatalogSerializer.ToBinary(
                        Populous.Data.AI.AiInspectorCatalogSerializer.FromJson(json, ContentTrust.Official));
                default:
                    throw new InvalidOperationException(sourceName + ": no AI content is called \""
                        + Path.GetFileNameWithoutExtension(sourceName) + "\"");
            }
        }

        // The appearance folder holds one manifest per file name (tribes, colours, people, models).
        private static byte[] BakeAppearance(string json, string sourceName)
        {
            switch (Path.GetFileNameWithoutExtension(sourceName))
            {
                case ContentPaths.TribesAppearanceName:
                    return AppearanceSerializer.ToBinary(AppearanceSerializer.TribesFromJson(json, ContentTrust.Official));
                case ContentPaths.ColoursAppearanceName:
                    return TribeColoursSerializer.ToBinary(TribeColoursSerializer.FromJson(json, ContentTrust.Official));
                case ContentPaths.PeopleAppearanceName:
                    return AppearanceSerializer.ToBinary(AppearanceSerializer.PeopleFromJson(json, ContentTrust.Official));
                case ContentPaths.ModelsAppearanceName:
                    return AppearanceSerializer.ToBinary(AppearanceSerializer.ModelsFromJson(json, ContentTrust.Official));
                default:
                    throw new InvalidOperationException(sourceName + ": no appearance manifest is called \""
                        + Path.GetFileNameWithoutExtension(sourceName) + "\"");
            }
        }

        private static string FolderOf(string relative)
        {
            int slash = relative.IndexOfAny(new[] { '/', '\\' });
            return slash < 0 ? string.Empty : relative.Substring(0, slash);
        }
    }
}
