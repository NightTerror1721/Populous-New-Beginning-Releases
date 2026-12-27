using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Populous.Conversion;
using Populous.Conversion.Worlds;
using Populous.Editor.Import;
using Populous.Formats.Import;
using Populous.Formats.Levels;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>Menu <c>Populous &gt; Worlds</c>: imports original worlds and draws the preview sheet.</summary>
    internal static class WorldGraphicsMenu
    {
        private const string Root = "Populous/Worlds/";

        /// <summary>Where the preview sheet goes (outside Assets: a review aid, never content).</summary>
        public const string PreviewSheetPath = "Temp/Populous/WorldPreviewSheet.png";

        [MenuItem(Root + "Import worlds of the campaign levels")]
        private static void ImportCampaignWorlds()
        {
            if (!TryInstall(out string install))
            {
                return;
            }

            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            HashSet<string> campaign = WorldGraphicsImporter.WorldsOfCampaignLevels();
            var importer = new WorldGraphicsImporter(new OriginalFolder(install), table);
            int count = 0;
            for (int landscape = 0; landscape < LandscapeCode.Count; landscape++)
            {
                if (campaign.Contains(table.WorldIdOf((byte)landscape)))
                {
                    importer.Import((byte)landscape, campaign);
                    count++;
                }
            }

            Debug.Log("Imported " + count + " worlds into " + WorldGraphicsImporter.CatalogPath + ".");
        }

        /// <summary>All 36 original worlds (campaign or not), so every level and world can be tested.</summary>
        [MenuItem(Root + "Import all original worlds")]
        private static void ImportAllWorlds()
        {
            if (!TryInstall(out string install))
            {
                return;
            }

            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            HashSet<string> campaign = WorldGraphicsImporter.WorldsOfCampaignLevels();
            var importer = new WorldGraphicsImporter(new OriginalFolder(install), table);
            try
            {
                for (int landscape = 0; landscape < LandscapeCode.Count; landscape++)
                {
                    EditorUtility.DisplayProgressBar("Populous", "Importing " + table.WorldIdOf((byte)landscape) + "…",
                        landscape / (float)LandscapeCode.Count);
                    importer.Import((byte)landscape, campaign);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("Imported " + LandscapeCode.Count + " worlds into " + WorldGraphicsImporter.CatalogPath + ".");
        }

        /// <summary>The world of campaign level 1 (the first world committed, plan F3, Q7).</summary>
        [MenuItem(Root + "Import the world of campaign level 1")]
        private static void ImportFirstLevelWorld()
        {
            if (!TryInstall(out string install))
            {
                return;
            }

            string level = System.IO.Path.Combine(ContentPaths.SourceRoot, ContentPaths.LevelsFolder, "campaign-01" + ContentPaths.SourceExtension);
            string worldId = Populous.Data.Levels.LevelSerializer.FromJson(File.ReadAllText(level), Populous.Data.Content.ContentTrust.Official).World;
            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            if (!table.TryLandscapeOf(worldId, out byte landscape))
            {
                Debug.LogError("Campaign level 1 uses \"" + worldId + "\", which is not an original world.");
                return;
            }

            var world = new WorldGraphicsImporter(new OriginalFolder(install), table).Import(landscape, WorldGraphicsImporter.WorldsOfCampaignLevels());
            Debug.Log("Imported " + world.Id + " (landscape " + world.SourceLetter + ").");
        }

        [MenuItem(Root + "Import one world…")]
        private static void ImportOneWorld()
        {
            if (!TryInstall(out string install))
            {
                return;
            }

            WorldPickerWindow.Show(landscape =>
            {
                OriginalWorldTable table = OriginalWorldTable.CreateDefault();
                var world = new WorldGraphicsImporter(new OriginalFolder(install), table).Import(landscape, WorldGraphicsImporter.WorldsOfCampaignLevels());
                Debug.Log("Imported " + world.Id + " (landscape " + world.SourceLetter + ").");
            });
        }

        [MenuItem(Root + "World preview sheet")]
        private static void PreviewSheet()
        {
            if (!TryInstall(out string install))
            {
                return;
            }

            string path = WritePreviewSheet(install, out string legend);
            Debug.Log("Wrote " + path + ". " + legend);
            EditorUtility.RevealInFinder(PreviewSheetPath);
        }

        /// <summary>Draws the sheet of all 36 worlds to <see cref="PreviewSheetPath"/>; the legend says which tile is which.</summary>
        internal static string WritePreviewSheet(string install, out string legend)
        {
            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            HashSet<string> campaign = WorldGraphicsImporter.WorldsOfCampaignLevels();
            var files = new OriginalFolder(install);
            var worlds = new List<OriginalWorldSource>(LandscapeCode.Count);
            var text = new StringBuilder("World preview sheet, ").Append(WorldPreviewSheet.Columns).Append(" tiles per row:\n");
            for (int landscape = 0; landscape < LandscapeCode.Count; landscape++)
            {
                worlds.Add(OriginalWorldSource.Read(files, (byte)landscape));
                string id = table.WorldIdOf((byte)landscape);
                text.Append(landscape).Append(" (").Append(LandscapeCode.ToLetter((byte)landscape)).Append("): ").Append(id)
                    .Append(campaign.Contains(id) ? " [campaign]" : string.Empty).Append('\n');
            }

            byte[] rgba = WorldPreviewSheet.Build(worlds, out int width, out int height);
            Directory.CreateDirectory(Path.GetDirectoryName(PreviewSheetPath) ?? ".");
            File.WriteAllBytes(PreviewSheetPath, PngEncoder.Encode(new ImageData(width, height, rgba)));

            legend = text.ToString();
            return PreviewSheetPath;
        }

        private static bool TryInstall(out string install)
        {
            install = OriginalInstallSettings.Path;
            if (OriginalInstallSettings.IsValid(install))
            {
                return true;
            }

            Debug.LogError("No original install at \"" + install + "\". Use Populous/Import original content/Set original install folder… first.");
            return false;
        }

        /// <summary>A small window to pick one landscape.</summary>
        private sealed class WorldPickerWindow : EditorWindow
        {
            private Action<byte> _onPick;
            private int _landscape = 12;

            public static void Show(Action<byte> onPick)
            {
                var window = GetWindow<WorldPickerWindow>(true, "Import one world");
                window._onPick = onPick;
                window.minSize = new Vector2(320, 80);
            }

            private void OnGUI()
            {
                OriginalWorldTable table = OriginalWorldTable.CreateDefault();
                var labels = new string[LandscapeCode.Count];
                for (int i = 0; i < labels.Length; i++)
                {
                    labels[i] = LandscapeCode.ToLetter((byte)i) + "  " + table.WorldIdOf((byte)i);
                }

                _landscape = EditorGUILayout.Popup("World", _landscape, labels);
                if (GUILayout.Button("Import"))
                {
                    Close();
                    _onPick?.Invoke((byte)_landscape);
                }
            }
        }
    }
}
