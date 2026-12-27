using System.Collections.Generic;
using System.IO;
using System.Text;
using Populous.Conversion;
using Populous.Conversion.Audio;
using Populous.Data.Audio;
using Populous.Data.Content;
using Populous.Editor.Content;
using Populous.Editor.Import;
using Populous.Formats.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Audio
{
    /// <summary>
    /// <c>Populous &gt; Import original content &gt; Import audio</c> (plan F14.1): writes every original sample under
    /// <c>Art/Audio/original</c> (bank samples as WAV, the 1.5's voices and music copied), rebuilds the clip table and, when
    /// missing, <c>Content/Audio/sounds.json</c> and <c>audio.json</c>. Unchanged files are not rewritten, so a re-import
    /// changes nothing. <c>sounds.json</c> is hand-edited after the first import; the second menu regenerates it.
    /// </summary>
    internal static class OriginalAudioImporter
    {
        /// <summary>Folder of the clips; a clip key is a path under it without extension.</summary>
        public const string ArtFolder = "Assets/Populous/Art/Audio";

        private const string Root = "Populous/Import original content/";

        /// <summary>The sounds file.</summary>
        public static string SoundsFile => ContentPaths.SourceRoot + "/" + ContentPaths.AudioFolder + "/sounds" + ContentPaths.SourceExtension;

        /// <summary>The rules file.</summary>
        public static string RulesFile => ContentPaths.SourceRoot + "/" + ContentPaths.AudioFolder + "/audio" + ContentPaths.SourceExtension;

        [MenuItem(Root + "Import audio")]
        private static void ImportMenu() => Import(false);

        [MenuItem(Root + "Regenerate sounds.json from the original")]
        private static void RegenerateMenu()
        {
            if (EditorUtility.DisplayDialog("Regenerate sounds.json", "Replace Content/Audio/sounds.json with the imported originals? Hand edits are lost.",
                "Replace", "Cancel"))
            {
                Import(true);
            }
        }

        /// <summary>Runs the import from the configured install.</summary>
        public static void Import(bool replaceSounds)
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            AudioImportResult result = AudioConverter.Convert(files);
            var writer = new ContentFileWriter();
            foreach (ImportedClip clip in result.Clips)
            {
                writer.AddBytes(ArtFolder + "/" + clip.Key + clip.Extension, AudioConverter.BytesOf(files, clip));
            }

            if (replaceSounds || !File.Exists(SoundsFile))
            {
                writer.AddText(SoundsFile, SoundSetSerializer.ToJson(result.Sounds));
            }

            if (!File.Exists(RulesFile))
            {
                writer.AddText(RulesFile, AudioRulesSerializer.ToJson(new AudioRules()));
            }

            IReadOnlyList<string> written = writer.Commit();
            AssetDatabase.Refresh();
            int clips = BuiltInAudioClipsBuilder.Rebuild();
            ContentBaker.BakeAll(ContentPaths.SourceRoot, ContentPaths.BakedRoot, onlyStale: true);
            AssetDatabase.Refresh();

            var text = new StringBuilder();
            text.Append("Audio: ").Append(result.Clips.Count).Append(" clips, ").Append(result.Sounds.Sounds.Count).Append(" sounds; ")
                .Append(written.Count).Append(" files written, ").Append(clips).Append(" clips in the table.");
            for (int i = 0; i < result.Warnings.Count; i++)
            {
                text.Append("\n  - ").Append(result.Warnings[i]);
            }

            Debug.Log(text.ToString());
        }

        [MenuItem(Root + "Check sounds.json against the clips")]
        private static void Check()
        {
            var table = AssetDatabase.LoadAssetAtPath<Populous.Audio.Clips.BuiltInAudioClips>(BuiltInAudioClipsBuilder.AssetPath);
            try
            {
                SoundSet set = SoundSetSerializer.FromJson(File.ReadAllText(SoundsFile), ContentTrust.Official);
                SoundCatalog catalog = SoundCatalog.Build(new[] { set }, table != null ? table.Contains : (System.Func<string, bool>)null);
                Debug.Log("Audio: sounds.json OK, " + catalog.Count + " sounds" + (table == null ? " (no clip table: clips not checked)" : string.Empty) + ".");
            }
            catch (System.Exception e) when (e is IOException || e is ContentFormatException)
            {
                Debug.LogError("Audio: " + e.Message);
            }
        }
    }
}
