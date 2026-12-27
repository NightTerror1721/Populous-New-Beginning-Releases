using System;
using System.Collections.Generic;
using System.IO;
using Populous.Audio.Clips;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Audio
{
    /// <summary>
    /// Regenerates <see cref="BuiltInAudioClips"/> (clip key → clip) from every <c>.wav</c> / <c>.ogg</c> under
    /// <see cref="OriginalAudioImporter.ArtFolder"/>: after an import and on demand (plan F14.1).
    /// </summary>
    internal static class BuiltInAudioClipsBuilder
    {
        /// <summary>Project path of the table.</summary>
        public const string AssetPath = BuiltInAudioClips.AssetPath;

        /// <summary>Rebuilds the table; returns the number of clips.</summary>
        [MenuItem("Populous/Import/Rebuild audio clip table")]
        public static int Rebuild()
        {
            var entries = new List<BuiltInAudioClips.Entry>();
            if (Directory.Exists(OriginalAudioImporter.ArtFolder))
            {
                foreach (string file in Directory.GetFiles(OriginalAudioImporter.ArtFolder, "*.*", SearchOption.AllDirectories))
                {
                    string extension = Path.GetExtension(file);
                    if (!string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase) && !string.Equals(extension, ".ogg", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string path = file.Replace('\\', '/');
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null)
                    {
                        continue;
                    }

                    string key = path.Substring(OriginalAudioImporter.ArtFolder.Length + 1);
                    entries.Add(new BuiltInAudioClips.Entry { Key = key.Substring(0, key.Length - extension.Length), Clip = clip });
                }
            }

            var table = AssetDatabase.LoadAssetAtPath<BuiltInAudioClips>(AssetPath);
            if (table == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath) ?? ".");
                table = ScriptableObject.CreateInstance<BuiltInAudioClips>();
                AssetDatabase.CreateAsset(table, AssetPath);
            }

            table.SetEntries(entries);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            return entries.Count;
        }
    }
}
