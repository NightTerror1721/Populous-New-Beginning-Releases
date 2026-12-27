using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Populous.Editor.Build
{
    /// <summary>
    /// The project as the shareable build needs it (plan F18.5.8), until it is disposed: the original's assets out of the
    /// <c>Resources</c> folders, its string tables out of the bundles, our identity in place of the personal build's. Nothing else
    /// may use the editor meanwhile.
    /// </summary>
    internal sealed class ShareableStaging : IDisposable
    {
        /// <summary>The group with the original's string tables, kept apart so that a build can go without it.</summary>
        public const string TextGroup = "Original-Texts";

        // No folder called Resources above or inside: Unity packs none of it unless something refers to it.
        private const string HeldBack = "Assets/Populous/HeldBack";

        // A build writes these: the identity, the services it turns on by itself, and the glyphs met so far.
        private static readonly string[] Rewritten =
        {
            "ProjectSettings/ProjectSettings.asset", "ProjectSettings/UnityConnectSettings.asset",
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset",
        };

        /// <summary>True while there is one.</summary>
        public static bool IsActive { get; private set; }

        private ShareableStaging()
        {
        }

        /// <summary>Changes the project.</summary>
        public static ShareableStaging Begin(ProvenanceMap map)
        {
            Restore();
            if (StagingJournal.Exists)
            {
                throw new InvalidOperationException("the last shareable build could not put everything back (see the console): " + HeldBack);
            }

            var staging = new ShareableStaging();
            try
            {
                staging.Stage(map);
                return staging;
            }
            catch
            {
                staging.Dispose();
                throw;
            }
        }

        /// <summary>Puts the project back.</summary>
        public void Dispose()
        {
            IsActive = false;
            Restore();
        }

        private void Stage(ProvenanceMap map)
        {
            var journal = new StagingJournal { Identity = GameIdentity.Read() };
            foreach (string path in HeldBackAssets.Find("Assets", map))
            {
                journal.From.Add(path);
                journal.To.Add(HeldBack + "/" + journal.To.Count + "-" + Path.GetFileName(path));
            }

            journal.Write();
            foreach (string file in Rewritten)
            {
                journal.Keep(file);
            }

            IsActive = true;
            if (!AssetDatabase.IsValidFolder(HeldBack))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(HeldBack).Replace('\\', '/'), Path.GetFileName(HeldBack));
            }

            for (int i = 0; i < journal.From.Count; i++)
            {
                Move(journal.From[i], journal.To[i]);
            }

            StripResources(map, journal);
            IncludeOriginalTexts(false);
            GameIdentity.Shareable().Apply();
        }

        // Assets of ours in Resources that lead to the original's (the HUD's themes to its sprites).
        private static void StripResources(ProvenanceMap map, StagingJournal journal)
        {
            var stripper = new ReferenceStripper(map);
            foreach (string folder in HeldBackAssets.ResourcesFolders("Assets"))
            {
                foreach (string file in Directory.GetFiles(folder, "*.asset", SearchOption.AllDirectories))
                {
                    string path = file.Replace('\\', '/');
                    if (!stripper.LeadsToBanned(path))
                    {
                        continue;
                    }

                    journal.Keep(path);
                    foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        stripper.Strip(asset, false);
                        AssetDatabase.SaveAssetIfDirty(asset);
                    }
                }
            }
        }

        // An editor that closed in the middle of a build left the project changed.
        [InitializeOnLoadMethod]
        private static void RestoreAfterACrash()
        {
            if (StagingJournal.Exists)
            {
                EditorApplication.delayCall += () =>
                {
                    if (!IsActive && !BuildPipeline.isBuildingPlayer)
                    {
                        Restore();
                    }
                };
            }
        }

        private static void Restore()
        {
            if (!StagingJournal.Exists)
            {
                return;
            }

            StagingJournal journal = StagingJournal.Read();
            bool whole = true;
            for (int i = 0; i < journal.From.Count; i++)
            {
                string from = journal.From[i], to = journal.To[i];
                if (File.Exists(to) || Directory.Exists(to))
                {
                    string error = AssetDatabase.MoveAsset(to, from);
                    if (error.Length > 0)
                    {
                        whole = false;
                        Debug.LogError("[Build] " + to + " belongs in " + from + ": " + error);
                    }
                }
            }

            IncludeOriginalTexts(true);
            journal.Identity.Apply();
            for (int i = 0; i < journal.Edited.Count; i++)
            {
                File.Copy(StagingJournal.CopyOf(i), journal.Edited[i], true);
                if (!journal.Edited[i].StartsWith(StagingJournal.SettingsFolder, StringComparison.Ordinal))
                {
                    AssetDatabase.ImportAsset(journal.Edited[i], ImportAssetOptions.ForceUpdate);
                }
            }

            if (!whole)
            {
                return; // the journal stays: the next start tries again
            }

            if (AssetDatabase.IsValidFolder(HeldBack) && Directory.GetFiles(HeldBack, "*", SearchOption.AllDirectories).Length == 0)
            {
                AssetDatabase.DeleteAsset(HeldBack);
            }

            StagingJournal.Delete();
        }

        private static void Move(string from, string to)
        {
            string error = AssetDatabase.MoveAsset(from, to);
            if (error.Length > 0)
            {
                throw new IOException(from + " could not be moved away: " + error);
            }
        }

        private static void IncludeOriginalTexts(bool include)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            AddressableAssetGroup group = settings != null ? settings.FindGroup(TextGroup) : null;
            if (group == null)
            {
                throw new InvalidOperationException("no Addressables group called " + TextGroup);
            }

            var schema = group.GetSchema<BundledAssetGroupSchema>();
            if (schema.IncludeInBuild != include)
            {
                schema.IncludeInBuild = include;
                AssetDatabase.SaveAssetIfDirty(schema);
            }
        }
    }
}
