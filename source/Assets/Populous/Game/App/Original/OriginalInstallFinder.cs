using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Populous.Conversion.Install;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>Looks for the player's copy of the original where the shops install it (plan F18.5.4).</summary>
    public static class OriginalInstallFinder
    {
        /// <summary>The best copy there is, or null. Looking is only a help: whatever goes wrong, the player can still choose the folder.</summary>
        public static InstallCopy Find()
        {
            try
            {
                return InstallLocator.Find(Candidates());
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return null;
            }
        }

        /// <summary>The places to start looking by hand: the drives, or the home folder and the root.</summary>
        public static IReadOnlyList<string> Places()
        {
            if (IsWindows)
            {
                return Drives();
            }

            string home = Home;
            return string.IsNullOrEmpty(home) ? new[] { "/" } : new[] { home, "/" };
        }

        private static bool IsWindows => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        private static string Home => Environment.GetEnvironmentVariable("HOME");

        private static IEnumerable<string> Candidates()
        {
            string gog = GogRegistry.InstallFolder();
            if (gog != null)
            {
                yield return gog;
            }

            foreach (string folder in GameFolders.Under(IsWindows ? LocalDrives() : LinuxRoots()))
            {
                yield return folder;
            }
        }

        // The home folder and the C: drives of the Wine prefixes: Wine's own, and those Lutris and Heroic make one per game.
        private static IEnumerable<string> LinuxRoots()
        {
            string home = Home;
            if (string.IsNullOrEmpty(home))
            {
                yield break;
            }

            yield return home;
            yield return Path.Combine(home, ".wine", "drive_c");
            foreach (string prefixes in new[] { Path.Combine(home, "Games"), Path.Combine(home, "Games", "Heroic", "Prefixes", "default") })
            {
                foreach (string prefix in InstallLocator.FoldersIn(prefixes))
                {
                    yield return Path.Combine(prefix, "drive_c");
                    yield return Path.Combine(prefix, "pfx", "drive_c");
                }
            }
        }

        // Not the network's: one that is away would stop the screen for many seconds. The player can still choose it by hand.
        private static IEnumerable<string> LocalDrives()
        {
            foreach (string drive in Drives())
            {
                if (!IsNetwork(drive))
                {
                    yield return drive;
                }
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint Remote = 4; // DRIVE_REMOTE

        // IL2CPP has no System.IO.DriveInfo.
        private static bool IsNetwork(string drive) => GetDriveType(drive) == Remote;

        [DllImport("kernel32.dll", EntryPoint = "GetDriveTypeW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint GetDriveType(string root);
#else
        private static bool IsNetwork(string drive) => false;
#endif

        private static string[] Drives()
        {
            try
            {
                return Directory.GetLogicalDrives();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new[] { "C:\\" };
            }
        }
    }
}
