using UnityEngine;
using UnityEngine.SceneManagement;

namespace Populous.App.Flow
{
    /// <summary>
    /// Scene flow of the game (plan F13.10): Boot → MainMenu → Match (the level picked in <see cref="PendingLevel"/>) → end
    /// screen → MainMenu. The menus, settings and texts live in one persistent <see cref="MenuServices"/> made on first use.
    /// </summary>
    public static class GameFlow
    {
        /// <summary>The scene the game starts from.</summary>
        public const string BootScene = "Boot";

        /// <summary>The main menu scene.</summary>
        public const string MainMenuScene = "MainMenu";

        /// <summary>The match scene.</summary>
        public const string MatchScene = "Match";

        /// <summary>The level the next match plays (level id), or null.</summary>
        public static string PendingLevel { get; set; }

        /// <summary>The skirmish the next match plays (plan F19.5.7), or null; wins over <see cref="PendingLevel"/>.</summary>
        public static Populous.Data.Skirmish.SkirmishSetup PendingSkirmish { get; set; }

        /// <summary>The save file the next match loads (plan F17.3), or null; wins over the other two.</summary>
        public static string PendingSave { get; set; }

        /// <summary>Why the last save asked from the main menu did not load (the main menu shows it once), or null.</summary>
        public static string LoadError { get; set; }

        /// <summary>True from a scene change being asked until the new scene loaded (screens must not reopen meanwhile).</summary>
        public static bool Leaving { get; private set; }

        /// <summary>The menus, or null before <see cref="Ensure"/>.</summary>
        public static MenuServices Services { get; private set; }

        /// <summary>The menus (made on first use, kept across scenes).</summary>
        public static MenuServices Ensure()
        {
            if (Services == null)
            {
                var go = new GameObject("Game flow");
                Object.DontDestroyOnLoad(go);
                Services = go.AddComponent<MenuServices>();
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }

            return Services;
        }

        /// <summary>Plays level <paramref name="levelId"/>.</summary>
        public static void StartLevel(string levelId)
        {
            PendingLevel = levelId;
            PendingSkirmish = null;
            PendingSave = null;
            Leave(MatchScene);
        }

        /// <summary>Plays <paramref name="setup"/> and keeps it as the last setup (P4) unless <paramref name="keepAsLast"/> is false.</summary>
        public static void StartSkirmish(Populous.Data.Skirmish.SkirmishSetup setup, bool keepAsLast = true)
        {
            PendingSkirmish = setup ?? throw new System.ArgumentNullException(nameof(setup));
            PendingLevel = null;
            PendingSave = null;
            try
            {
                if (keepAsLast)
                {
                    Settings.SkirmishStore.Save(setup, Settings.SkirmishStore.LastPath(Application.persistentDataPath));
                }
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                Debug.LogWarning("[GameFlow] last skirmish not saved: " + e.Message);
            }

            Leave(MatchScene);
        }

        /// <summary>Plays the match saved in <paramref name="path"/> (plan F17.3: the Load screen of the main menu).</summary>
        public static void LoadSave(string path)
        {
            PendingSave = path ?? throw new System.ArgumentNullException(nameof(path));
            PendingLevel = null;
            PendingSkirmish = null;
            Leave(MatchScene);
        }

        /// <summary>Back to the main menu.</summary>
        public static void ToMainMenu()
        {
            Leave(MainMenuScene);
        }

        /// <summary>
        /// Asks for the player's copy of the original again (plan F18.5.5, D14) and comes back to the main menu. The menus go
        /// first: they are drawn with what is about to change.
        /// </summary>
        public static void ImportAgain()
        {
            _importAgain = true;
            MenuServices services = Services;
            Leave(BootScene);
            if (services != null)
            {
                Object.Destroy(services.gameObject);
            }
        }

        /// <summary>True once after <see cref="ImportAgain"/>.</summary>
        internal static bool TakeImportAgain()
        {
            bool asked = _importAgain;
            _importAgain = false;
            return asked;
        }

        /// <summary>Saves the settings and quits.</summary>
        public static void Quit()
        {
            Services?.Binder.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static bool _importAgain;

        private static void Leave(string scene)
        {
            Leaving = true;
            Services?.Host.Stack.CloseAll();
            SceneManager.LoadScene(scene);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Leaving = false;
                Services?.Host.Stack.CloseAll();
            }
        }

        internal static void Forget(MenuServices services)
        {
            if (Services == services)
            {
                Services = null;
            }
        }
    }
}
