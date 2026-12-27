using System.IO;
using UnityEditor;

namespace Populous.Editor.Import
{
    /// <summary>The folder of the original game install, kept in <see cref="EditorPrefs"/> (per machine, never committed).</summary>
    internal static class OriginalInstallSettings
    {
        /// <summary>EditorPrefs key.</summary>
        public const string PrefsKey = "Populous.OriginalInstall";

        /// <summary>Where GOG's launcher installs the game.</summary>
        public const string DefaultPath = @"C:\GOG Galaxy\Games\Populous 3";

        /// <summary>The configured folder (the GOG default when none is set).</summary>
        public static string Path
        {
            get => EditorPrefs.GetString(PrefsKey, DefaultPath);
            set => EditorPrefs.SetString(PrefsKey, value);
        }

        /// <summary>True when <paramref name="folder"/> looks like an install (it has <c>levels/constant.dat</c>).</summary>
        public static bool IsValid(string folder) =>
            !string.IsNullOrEmpty(folder) && File.Exists(System.IO.Path.Combine(folder, "levels", "constant.dat"));
    }
}
