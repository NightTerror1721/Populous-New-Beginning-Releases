using System;
using Populous.App.Original;
using Populous.Conversion;
using Populous.Conversion.Install;
using Populous.Conversion.Pack;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Import
{
    /// <summary>
    /// Menu <c>Populous &gt; Player's pack</c> (plan F18.5.3): makes the pack a player's first start makes, from the developer's
    /// copy, and plays from it instead of from the project's own assets, to see both side by side. Without one, playing from it
    /// from the Boot scene shows the first start.
    /// </summary>
    internal static class PlayerPackMenu
    {
        private const string BuildItem = "Populous/Player's pack/Build it from the original";
        private const string PlayItem = "Populous/Player's pack/Play from it";

        /// <summary>Makes the pack in <see cref="GameAssets.EditorPackFolder"/>, or repairs it.</summary>
        [MenuItem(BuildItem)]
        public static void Build()
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            var sources = new ConversionSources(files, ShippedSupplement.Load());
            PackSource source = InstallLocator.At(OriginalInstallSettings.Path).Source; // another kind of copy: another pack
            try
            {
                new PackBuilder(ConversionSteps.All()).Build(GameAssets.EditorPackFolder, sources, source, default, new Bar());
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            foreach (string note in sources.Notes)
            {
                Debug.LogWarning("Player's pack: " + note);
            }

            Debug.Log("Player's pack: ready in " + GameAssets.EditorPackFolder);
        }

        [MenuItem(PlayItem)]
        private static void Toggle() => EditorPrefs.SetBool(GameAssets.EditorPackKey, !EditorPrefs.GetBool(GameAssets.EditorPackKey));

        [MenuItem(PlayItem, true)]
        private static bool CanToggle()
        {
            Menu.SetChecked(PlayItem, EditorPrefs.GetBool(GameAssets.EditorPackKey));
            return !EditorApplication.isPlaying;
        }

        // Not Progress<T>: it reports later, on another turn of the editor's loop.
        private sealed class Bar : IProgress<PackProgress>
        {
            public void Report(PackProgress value) =>
                EditorUtility.DisplayProgressBar("Player's pack", value.Family ?? string.Empty, (float)value.Done / value.Total);
        }
    }
}
