using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.App.Settings
{
    /// <summary>
    /// The player's folder under another company or name of the game: the build before it had its name
    /// and, for the shareable build, the personal one (<c>Bullfrog/Populous New Beginning</c>). All are under the same parent:
    /// LocalLow on Windows, <c>~/.config/unity3d</c> on Linux. The player's own files (settings, last skirmish, skirmish presets,
    /// saves, replays) are copied once into a new folder that has no settings yet; the engine's files (logs, analytics, test
    /// results) stay behind.
    /// </summary>
    public static class OldDataFolder
    {
        /// <summary>The company and product folders, the latest first.</summary>
        public static readonly string[][] OldParts =
        {
            new[] { "Bullfrog", "Populous New Beginning" },
        };

        /// <summary>The player's files at the top of the folder (the settings last: copied, the move is done).</summary>
        public static readonly string[] Files = { SkirmishStore.LastFileName, SettingsStore.FileName };

        /// <summary>The player's folders, copied whole.</summary>
        public static readonly string[] Folders = { "Saves", "Replays", SkirmishStore.PresetFolder };

        /// <summary>The latest old folder there is for the current <paramref name="dataPath"/> with the player's settings, or null.</summary>
        public static string For(string dataPath)
        {
            DirectoryInfo company = Directory.GetParent(Path.GetFullPath(dataPath.TrimEnd('/', '\\')));
            DirectoryInfo root = company?.Parent;
            if (root == null)
            {
                return null;
            }

            foreach (string[] parts in OldParts)
            {
                string old = Path.Combine(root.FullName, parts[0], parts[1]);
                if (PathsEqual(old, dataPath))
                {
                    continue;
                }

                if (File.Exists(SettingsStore.PathIn(old)))
                {
                    return old;
                }
            }

            return null;
        }

        /// <summary>
        /// Copies the player's files from the old folder into <paramref name="dataPath"/> when that has no settings yet.
        /// Returns the number copied. Never deletes the old folder or overwrites a file; the settings go last, so a copy that
        /// stopped half-way is finished on the next start.
        /// </summary>
        public static int CopyInto(string dataPath)
        {
            string old = File.Exists(SettingsStore.PathIn(dataPath)) ? null : For(dataPath);
            if (old == null)
            {
                return 0;
            }

            var files = new List<string>();
            foreach (string folder in Folders)
            {
                string from = Path.Combine(old, folder);
                if (Directory.Exists(from))
                {
                    files.AddRange(Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories));
                }
            }

            foreach (string name in Files)
            {
                files.Add(Path.Combine(old, name));
            }

            int copied = 0;
            foreach (string file in files)
            {
                string to = Path.Combine(dataPath, Path.GetRelativePath(old, file));
                if (!File.Exists(file) || File.Exists(to))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(file, to, false);
                copied++;
            }

            return copied;
        }

        private static bool PathsEqual(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase);
    }
}
