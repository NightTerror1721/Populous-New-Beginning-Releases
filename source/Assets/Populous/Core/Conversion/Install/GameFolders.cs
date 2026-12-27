using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.Conversion.Install
{
    /// <summary>The folders where a copy of the original is usually installed (plan F18.5.4).</summary>
    public static class GameFolders
    {
        private const string Name = "populous";

        // Where the shops and their Linux launchers put their games, from a drive, a Wine prefix's or the home folder.
        private static readonly string[] Shelves =
        {
            "", "Games", "GOG Games", "GOG Galaxy/Games", "Program Files (x86)/GOG Galaxy/Games", "Program Files/GOG Galaxy/Games",
            "Program Files (x86)/GOG.com", "SteamLibrary/steamapps/common", "Steam/steamapps/common", "Program Files (x86)/Steam/steamapps/common",
            "Program Files/Steam/steamapps/common", "Games/Steam/steamapps/common", "Games/SteamLibrary/steamapps/common",
            "Epic Games", "Program Files/Epic Games", "Program Files (x86)/Epic Games", "Games/Epic Games", "Program Files (x86)", "Program Files",
            "Program Files (x86)/Bullfrog", "Program Files/Bullfrog", "Bullfrog", "Games/Heroic", ".steam/steam/steamapps/common",
            ".local/share/Steam/steamapps/common", ".var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common",
        };

        /// <summary>
        /// The folders named after the game in the usual places under <paramref name="roots"/>, and those right inside them: some
        /// installers make one in the other.
        /// </summary>
        public static IEnumerable<string> Under(IEnumerable<string> roots)
        {
            if (roots == null)
            {
                throw new ArgumentNullException(nameof(roots));
            }

            foreach (string root in roots)
            {
                foreach (string shelf in Shelves)
                {
                    foreach (string folder in InstallLocator.FoldersIn(Path.Combine(root, shelf.Replace('/', Path.DirectorySeparatorChar))))
                    {
                        if (Path.GetFileName(folder).IndexOf(Name, StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }

                        yield return folder;
                        foreach (string inside in InstallLocator.FoldersIn(folder))
                        {
                            yield return inside;
                        }
                    }
                }
            }
        }
    }
}
