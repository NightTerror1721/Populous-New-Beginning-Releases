using System;
using System.IO;
using Populous.App.Original;
using Populous.Conversion;
using Populous.Conversion.Audio;
using Populous.Conversion.People;
using Populous.Formats.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Import
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Shamans 5-8 and voices from the 1.5</c> (plan F18.5.6): writes what the 1.5's shaman sprites
    /// differ from the original's and its sixteen spell voices, the only work of others the game ships.
    /// </summary>
    internal static class CommunityArtExtractor
    {
        private const string Resources = "Assets/Populous/Resources/";

        /// <summary>Writes them from the developer's copy, which needs the 1.5.</summary>
        [MenuItem("Populous/Import/Shamans 5-8 and voices from the 1.5")]
        public static void Extract()
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            byte[] patch = ModernShamans.Extract(files);
            File.WriteAllBytes(Resources + ShippedSupplement.Shamans + ".bytes", patch);
            int voices = 0;
            foreach (ImportedClip clip in AudioConverter.Convert(files).Clips)
            {
                if (clip.Key.StartsWith(AudioImport.Voices15Folder, StringComparison.Ordinal))
                {
                    string name = clip.Key.Substring(AudioImport.Voices15Folder.Length);
                    File.WriteAllBytes(Resources + ShippedSupplement.Voices + "/" + name + ".bytes", AudioConverter.BytesOf(files, clip));
                    voices++;
                }
            }

            AssetDatabase.Refresh();
            Debug.Log("From the 1.5: shamans 5-8 (" + patch.Length + " bytes) and " + voices + " voices");
        }
    }
}
