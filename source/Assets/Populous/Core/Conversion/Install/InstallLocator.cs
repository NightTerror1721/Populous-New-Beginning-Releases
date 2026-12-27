using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.Conversion.Install
{
    /// <summary>Finds copies of the original in folders on disk (plan F18.5.4).</summary>
    public static class InstallLocator
    {
        private const int Parents = 2;

        /// <summary>The best copy in <paramref name="folders"/>: a complete one with the 1.5, a complete one, any other; null when none has a copy.</summary>
        public static InstallCopy Find(IEnumerable<string> folders)
        {
            if (folders == null)
            {
                throw new ArgumentNullException(nameof(folders));
            }

            InstallCopy best = null;
            foreach (string folder in folders)
            {
                best = Better(best, Check(folder));
            }

            return best != null && RankOf(best) > 0 ? best : null;
        }

        /// <summary>
        /// The copy a player means by <paramref name="folder"/>: there, right inside (the shop's folder) or just above (its data
        /// folder). Without one, what the folder itself is.
        /// </summary>
        public static InstallCopy At(string folder)
        {
            InstallCopy own = Check(folder);
            if (RankOf(own) > 0)
            {
                return own;
            }

            InstallCopy inside = Find(FoldersIn(folder));
            if (inside != null)
            {
                return inside;
            }

            string parent = folder;
            for (int i = 0; i < Parents; i++)
            {
                parent = ParentOf(parent);
                if (parent == null)
                {
                    break;
                }

                InstallCopy above = Check(parent);
                if (RankOf(above) > 0)
                {
                    return above;
                }
            }

            return own;
        }

        /// <summary>The folders right inside <paramref name="folder"/>, sorted; none when it cannot be listed.</summary>
        public static IReadOnlyList<string> FoldersIn(string folder)
        {
            try
            {
                string[] folders = Directory.GetDirectories(folder);
                Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
                return folders;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>The folder that holds <paramref name="folder"/>, or null for a drive's root or what is no path.</summary>
        public static string ParentOf(string folder)
        {
            try
            {
                // Not trimmed at a root: "D:" is the drive's current folder, not its root.
                string root = Path.GetPathRoot(folder) ?? string.Empty;
                return folder.Length > root.Length ? Directory.GetParent(folder.TrimEnd('/', '\\'))?.FullName : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return null;
            }
        }

        private static InstallCopy Check(string folder) => new InstallCopy(folder, InstallProbe.Check(new OriginalFolder(folder)));

        private static InstallCopy Better(InstallCopy a, InstallCopy b) => a == null || RankOf(b) > RankOf(a) ? b : a;

        private static int RankOf(InstallCopy copy)
        {
            int patch = copy.Report.HasPatch15 ? 1 : 0;
            switch (copy.Report.State)
            {
                case InstallState.Complete:
                    return 3 + patch;
                case InstallState.Incomplete:
                    return 2;
                case InstallState.Unreadable:
                    return 1;
                default:
                    return 0;
            }
        }
    }
}
