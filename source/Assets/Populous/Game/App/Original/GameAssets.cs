using System;
using System.IO;
using Populous.Conversion.Pack;
using Populous.Core.Diagnostics;
using Populous.Data.Content;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>
    /// The source of the original's assets this game runs with, picked once, on first use. The project's own, unless a
    /// development build is started with <c>-original-pack &lt;folder&gt;</c>, the folder that holds a pack. The shareable build has
    /// none of the original's (plan F18.5.8): its pack is in the player's data.
    /// </summary>
    public static class GameAssets
    {
        /// <summary>The command line option that names the folder of a pack.</summary>
        public const string PackOption = "-original-pack";

#if UNITY_EDITOR
        /// <summary>Where the editor keeps a pack made of the developer's copy (menu <c>Populous &gt; Player's pack</c>).</summary>
        public const string EditorPackFolder = "Library/OriginalPack";

        /// <summary>The editor preference that plays from it.</summary>
        public const string EditorPackKey = "Populous.PlayFromPack";
#endif

        /// <summary>Folder of the pack under the player's data, in the shareable build.</summary>
        public const string PlayersFolder = "Original";

        /// <summary>True in the shareable build, which holds nothing of the original.</summary>
        public static bool IsShareable { get; } =
#if POPULOUS_SHAREABLE
            true;
#else
            false;
#endif

        private static IGameAssets _current;
        private static string _packFolder;
        private static bool _knowsPackFolder;

        /// <summary>The source in use.</summary>
        public static IGameAssets Current => _current ??= PackOrProject(PackFolder);

        /// <summary>The folder that holds the pack this game runs with, or null when it runs with the project's own assets.</summary>
        public static string PackFolder
        {
            get
            {
                if (!_knowsPackFolder)
                {
                    PackFolder = FolderIn(Arguments()) ?? (IsShareable ? Path.Combine(Application.persistentDataPath, PlayersFolder) : null);
                }

                return _packFolder;
            }

            internal set
            {
                _packFolder = value;
                _knowsPackFolder = true;
            }
        }

        /// <summary>The copy <see cref="PackFolder"/>'s pack was made from, or null without a pack.</summary>
        public static PackSource? PackCopy => PackFolder != null ? PackReader.Open(PackFolder)?.Manifest.Source : null;

        /// <summary>False when the game must run with a pack and has none, or none it can read: the original has to be imported first.</summary>
        public static bool IsReady()
        {
            if (_current == null && PackFolder != null)
            {
                _current = TryOpen(PackFolder);
                return _current != null;
            }

            return true;
        }

        /// <summary>Uses <paramref name="assets"/> from now on (null: picks again) and gives the one before, or null, which the caller owns now.</summary>
        public static IGameAssets Use(IGameAssets assets)
        {
            IGameAssets before = _current;
            _current = assets;
            return before;
        }

        /// <summary>The source of the pack in <paramref name="folder"/>, which the caller owns; null when there is none for this version or it is damaged.</summary>
        public static IGameAssets OpenPack(string folder)
        {
            PackReader pack = PackReader.Open(folder);
            return pack != null && pack.FindDamaged().Count == 0 ? new PackAssets(pack) : null;
        }

        /// <summary>The source <paramref name="arguments"/> ask for; the project's own when its pack cannot be opened.</summary>
        internal static IGameAssets Pick(string[] arguments) => PackOrProject(FolderIn(arguments));

        private static string FolderIn(string[] arguments)
        {
            int option = Array.IndexOf(arguments, PackOption);
            return option >= 0 && option + 1 < arguments.Length ? arguments[option + 1] : null;
        }

        private static IGameAssets PackOrProject(string folder)
        {
            if (folder == null)
            {
                return new BuiltInAssets();
            }

            IGameAssets pack = TryOpen(folder);
            if (pack == null)
            {
                Debug.LogWarning("[Assets] no whole pack in " + folder + ": the project's own assets.");
            }

            return pack ?? new BuiltInAssets();
        }

        private static IGameAssets TryOpen(string folder)
        {
            try
            {
                IGameAssets pack = OpenPack(folder);
                if (pack != null)
                {
                    Debug.Log("[Assets] the original's assets come from the pack in " + folder);
                    return pack;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ContentFormatException)
            {
                Debug.LogWarning("[Assets] " + e.Message);
            }

            return null;
        }

        private static string[] Arguments()
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorPrefs.GetBool(EditorPackKey))
            {
                return new[] { PackOption, EditorPackFolder };
            }
#endif
            return DevBuild.Enabled ? Environment.GetCommandLineArgs() : Array.Empty<string>();
        }

        // Play mode without a domain reload keeps statics: the last session's source must not outlive it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Drop();
            _knowsPackFolder = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

        private static void Drop()
        {
            (_current as IDisposable)?.Dispose();
            _current = null;
        }

#if UNITY_EDITOR
        // Here and not on the next play: a domain reload would forget the source and leave its textures in the editor.
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.EnteredEditMode)
            {
                Drop();
            }
        }
#endif
    }
}
