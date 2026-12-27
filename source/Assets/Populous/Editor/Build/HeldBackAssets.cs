using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.Editor.Build
{
    /// <summary>
    /// What a build would pack although nothing refers to it: the banned files and folders inside every <c>Resources</c> folder. The
    /// shareable build moves them away while it is made.
    /// </summary>
    internal static class HeldBackAssets
    {
        private const string ResourcesFolder = "Resources";
        private const string EditorFolder = "Editor";
        private const string MetaExtension = ".meta";

        /// <summary>
        /// The banned files in the <c>Resources</c> folders under <paramref name="assets"/> (the project's <c>Assets</c>, as a relative
        /// path), sorted; a folder in place of its files when all of them are banned.
        /// </summary>
        public static List<string> Find(string assets, ProvenanceMap map)
        {
            var found = new List<string>();
            foreach (string folder in ResourcesFolders(assets))
            {
                if (AddBanned(folder, map, found))
                {
                    found.Add(folder);
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        /// <summary>Every <c>Resources</c> folder outside an <c>Editor</c> one: Unity packs them whole.</summary>
        public static List<string> ResourcesFolders(string assets)
        {
            var found = new List<string>();
            AddResources(assets, found);
            return found;
        }

        private static void AddResources(string folder, List<string> found)
        {
            foreach (string child in Directory.GetDirectories(folder))
            {
                string name = Path.GetFileName(child), path = Slashed(child);
                if (name == ResourcesFolder)
                {
                    found.Add(path);
                }
                else if (name != EditorFolder && name[0] != '.' && !name.EndsWith("~", StringComparison.Ordinal))
                {
                    AddResources(path, found);
                }
            }
        }

        // True when the folder holds files and all are banned: the caller takes it whole. Else its banned parts are added here.
        private static bool AddBanned(string folder, ProvenanceMap map, List<string> found)
        {
            var banned = new List<string>();
            bool all = true, any = false;
            foreach (string file in Directory.GetFiles(folder))
            {
                if (file.EndsWith(MetaExtension, StringComparison.Ordinal))
                {
                    continue;
                }

                any = true;
                if (map.IsBanned(Slashed(file)))
                {
                    banned.Add(Slashed(file));
                }
                else
                {
                    all = false;
                }
            }

            foreach (string child in Directory.GetDirectories(folder))
            {
                if (AddBanned(Slashed(child), map, found))
                {
                    any = true;
                    banned.Add(Slashed(child));
                }
                else if (Directory.GetFiles(child, "*", SearchOption.AllDirectories).Length > 0)
                {
                    any = true;
                    all = false;
                }
            }

            if (any && all)
            {
                return true;
            }

            found.AddRange(banned);
            return false;
        }

        private static string Slashed(string path) => path.Replace('\\', '/');
    }
}
