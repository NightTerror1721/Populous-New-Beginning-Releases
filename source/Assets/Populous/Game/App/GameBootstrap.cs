using System;
using Populous.App.Diagnostics;
using Populous.App.Original;
using Populous.Core.Diagnostics;
using Populous.Scripting.Lua;
using UnityEngine;

namespace Populous.App
{
    /// <summary>
    /// Composition root: the only place that creates services and wires interfaces to implementations.
    /// Lives in the Boot scene. Thin on purpose; it grows phase by phase.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private LogLevel _minimumLogLevel = LogLevel.Info;

        private ILog _log;

        private void Awake()
        {
            _log = new UnityLog(_minimumLogLevel);
            _log.Info(LogCategories.App,
                Application.productName + " " + Application.version + " starting (" + Application.platform + ")");

            CheckLua();
            MoveOldData();

            DontDestroyOnLoad(gameObject);
        }

        /// <summary>Starts without the intro videos (tests; the command line's <c>-nointro</c> does the same).</summary>
        public static bool SkipIntro { get; set; }

        // Play mode without a domain reload keeps statics: start from the defaults.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SkipIntro = false;
            _intro = null;
            Flow.GameFlow.TakeImportAgain();
        }

        /// <summary>The intro videos playing, or null.</summary>
        public static Populous.App.Intro.IntroPlayer Intro => _intro != null ? _intro : null; // a destroyed one is none

        private static Populous.App.Intro.IntroPlayer _intro;

        // F13.10: from Boot the game goes to the main menu (settings loaded and applied there first), after the Bullfrog logo
        // and the intro in the menus' language (the original plays them before its front end).
        private void Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != Flow.GameFlow.BootScene)
            {
                return;
            }

            bool again = Flow.GameFlow.TakeImportAgain();
            if (again || !GameAssets.IsReady())
            {
                FirstStartScreen.Show(GameAssets.PackFolder, again, made => OnFirstStartEnded(made, again));
                return;
            }

            PlayIntro();
        }

        // F18.5.5: the menus, made after this, take the pack's assets.
        private static void OnFirstStartEnded(bool made, bool again)
        {
            if (made)
            {
                (GameAssets.Use(null) as IDisposable)?.Dispose();
            }

            if (again)
            {
                ToMainMenu();
            }
            else if (made)
            {
                PlayIntro();
            }
            else
            {
                Flow.GameFlow.Quit();
            }
        }

        private static void PlayIntro()
        {
            Flow.MenuServices services = Flow.GameFlow.Ensure();
            if (SkipIntro || Populous.App.Intro.IntroVideos.SkippedBy(Environment.GetCommandLineArgs()))
            {
                ToMainMenu();
                return;
            }

            float volume = services.Binder.Settings.MasterVolume / 100f;
            _intro = Populous.App.Intro.IntroPlayer.Play(
                GameAssets.Current.IntroVideos(services.Text.Language), volume, ToMainMenu);
        }

        private static void ToMainMenu()
        {
            _intro = null;
            UnityEngine.SceneManagement.SceneManager.LoadScene(Flow.GameFlow.MainMenuScene);
        }

        // The folder of a build with another company or name: copied once into this one's.
        private void MoveOldData()
        {
            try
            {
                string old = Settings.OldDataFolder.For(Application.persistentDataPath);
                int copied = Settings.OldDataFolder.CopyInto(Application.persistentDataPath);
                if (copied > 0)
                {
                    _log.Info(LogCategories.App, copied + " file(s) copied from " + old);
                }
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                _log.Error(LogCategories.App, "Old data folder not copied: " + exception.Message);
            }
        }

        // Proves the native Lua plugin loads on this platform (the editor and a player load plugins differently).
        private void CheckLua()
        {
            try
            {
                using (var lua = new LuaState())
                {
                    lua.Execute("return _VERSION", "=boot", 1);
                    string version = lua.ToStringValue(-1) ?? "unknown version";
                    lua.Pop(1);
                    _log.Info(LogCategories.Scripting, version + " loaded");
                }
            }
            catch (Exception exception) when (exception is LuaException || exception is DllNotFoundException
                || exception is EntryPointNotFoundException || exception is BadImageFormatException)
            {
                _log.Error(LogCategories.Scripting, "Lua could not start: " + exception.Message);
            }
        }
    }
}
