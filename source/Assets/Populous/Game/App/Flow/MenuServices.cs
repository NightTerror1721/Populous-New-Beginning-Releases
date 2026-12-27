using System.Collections.Generic;
using Populous.App.Content;
using Populous.App.Matches;
using Populous.App.Original;
using Populous.App.Settings;
using Populous.App.Updates;
using Populous.Data.Content;
using Populous.Data.Ui;
using Populous.Data.Updates;
using Populous.Input.Controls;
using Populous.Input.Menus;
using Populous.UI.Hud.Rendering;
using Populous.UI.Menus;
using Populous.UI.Menus.Screens;
using Populous.UI.Text;
using Populous.UI.Theme;
using Populous.UI.Tooltips;
using UnityEngine;

namespace Populous.App.Flow
{
    /// <summary>
    /// The persistent menu side of the game (plan F13.9 / F13.10): settings (loaded and applied at start), the texts, the
    /// screen host with its own atlas (the theme's), key rebinding, and the actions every scene shares (open, quit, start a
    /// level). Runs before the scene's scripts so the menus take their input first.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class MenuServices : MonoBehaviour
    {
        private HudAtlas _atlas;
        private PopulousControls _controls;
        private Populous.DevConsole.Menus.MenuConsoleCommands _console;

        /// <summary>The settings.</summary>
        public GameSettings Settings => Binder.Settings;

        /// <summary>The settings binder.</summary>
        public SettingsBinder Binder { get; private set; }

        /// <summary>The menus.</summary>
        public ScreenHost Host { get; private set; }

        /// <summary>The texts.</summary>
        public ITextSource Text { get; private set; }

        /// <summary>Key rebinding (on a control map of its own; matches load the overrides).</summary>
        public RebindService Rebind { get; private set; }

        /// <summary>The menus' input (the <c>Menu</c> map of the control map).</summary>
        public MenuInputReader Input { get; private set; }

        /// <summary>The skirmish screen (plan F19.5.6).</summary>
        public SkirmishScreen Skirmish { get; } = new SkirmishScreen(new BakedSkirmishContent());

        /// <summary>The Save and Load screens (plan F17.3 S.7).</summary>
        public SaveLoadScreens Saves { get; } = new SaveLoadScreens(new AppSaveScreenServices());

        /// <summary>The match on screen for the Save and Load screens (set by the match scene), or null.</summary>
        public IMatchSaves MatchSaves { get; set; }

        /// <summary>The credits screen's lines (<c>Content/Ui/credits.json</c>).</summary>
        public CreditsRows CreditLines { get; } = new CreditsRows();

        /// <summary>Tells of a newer version in the main menu.</summary>
        public UpdateNotice Updates { get; private set; }

        /// <summary>The level ids (the levels screen's rows).</summary>
        public LevelRows Levels { get; } = new LevelRows();

        /// <summary>True when the menus take the pointer at <paramref name="screen"/> or took a key or press this frame.</summary>
        public bool TakesInput(Vector2 screen) =>
            Host != null && (Host.CapturesPointer(screen) || Host.KeyFrame == Time.frameCount || Host.PressFrame == Time.frameCount);

        private void Awake()
        {
            string path = SettingsStore.PathIn(Application.persistentDataPath);
            GameSettings settings = SettingsStore.Load(path, out string error);
            if (error != null)
            {
                Debug.LogWarning("[Settings] " + path + " unreadable (" + error + "): defaults.");
            }

            Binder = new SettingsBinder(settings, path);
            Text = new LocalizedTextSource(GameAssets.Current.Texts(new UnityTextTables()), WorldTooltipTexts.SystemLanguage);
            _themeName = MatchHudInstaller.ThemeFor(settings.Theme);
            HudTheme theme = MatchHudInstaller.LoadTheme(_themeName);
            _atlas = HudAtlas.Build(theme.Sprites, theme.Filter);
            Host = new ScreenHost(LoadScreens(), _atlas, Text, GameAssets.Current.Sprites, fonts: FontsFor(settings.ClearFont));
            Host.Actions.Unknown += id => Debug.LogWarning("[Menus] unknown action or condition '" + id + "'.");
            _controls = new PopulousControls();
            Input = new MenuInputReader(_controls);
            Host.Input = Input;
            Rebind = new RebindService(new KeyBindings(_controls.asset)); // the asset's own keys are the defaults
            KeyBindings.UseShortcutResolution();
            Binder.Register(Host.Binding, Host.Actions, Text, Rebind);
            Binder.OpenScreen = id => Host.Open(id);
            Host.Rebind = Binder.Rebind;
            Host.PointerBlocked = () => Rebind.IsRebinding;
            Host.KeysBlocked = ConsoleOpen;
            Binder.ApplyAll();
            Binder.Changed += OnSettingsChanged;
            Host.Binding.RegisterRows("levels", Levels);
            CreditLines.Credits = LoadCredits();
            Host.Binding.RegisterRows(CreditsRows.Binding, CreditLines);
            Host.Actions.Register("game.start", (c, arg) => GameFlow.StartLevel(arg));
            Host.Actions.Register("game.quit", (c, arg) => GameFlow.Quit());
            Host.Actions.Register("game.toMainMenu", (c, arg) => GameFlow.ToMainMenu());
            Host.Actions.RegisterCondition("feature.campaign", arg => GameFeatures.Campaign); // first release: hidden in release players
            Host.Binding.RegisterText("app.version", () => "v" + Application.version);
            Host.Actions.RegisterCondition("game.inMatch", arg => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != GameFlow.MainMenuScene);
            RegisterOriginal();
            RegisterUpdates();
            new MenuTestScreen().Register(Host);
            Skirmish.Register(Host);
            Saves.Register(Host, () => MatchSaves);
            _console = new Populous.DevConsole.Menus.MenuConsoleCommands(id => Host.Open(id));
            QFSW.QC.QuantumRegistry.RegisterObject(_console);
        }

        // F18.5.5 (D14): the options' lines about the imported copy, only in a game that runs from one.
        private void RegisterOriginal()
        {
            Populous.Conversion.Pack.PackSource? copy = GameAssets.PackCopy;
            Host.Actions.RegisterCondition("original.imported", arg => copy != null);
            Host.Actions.RegisterCondition("original.canImport",
                arg => copy != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == GameFlow.MainMenuScene);
            Host.Binding.RegisterText("original.copy",
                () => copy == null ? string.Empty : Text.Get(TextKey.Ui(copy.Value.Patched ? "ui.options.importedPatched" : "ui.options.importedClean")));
            Host.Actions.Register("original.importAgain", (c, arg) => GameFlow.ImportAgain());
        }

        // The editor never asks: only a build has a version a player can replace.
        private void RegisterUpdates()
        {
            bool known = GameVersion.TryParse(Application.version, out GameVersion current);
            Updates = new UpdateNotice(known && !Application.isEditor ? new WebVersionSource() : null, current, () => Settings.UpdateNotice,
                Application.OpenURL, message => Debug.Log("[Updates] " + message));
            Updates.Register(Host, Text);
        }

        private void Update()
        {
            if (_themeDirty)
            {
                _themeDirty = false;
                ApplyFont();
                ApplyTheme(); // a frame later: the change came from a widget of the views it rebuilds
            }

            Host?.Update();
            ApplyMouseConfine();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            ApplyMouseConfine();
        }

        // PR B: controls.mouseConfine. Set only when it changes (the editor's Esc and other windows may free the pointer too).
        private void ApplyMouseConfine()
        {
            GameSettings s = Binder?.Settings;
            if (s == null)
            {
                return;
            }

            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.handle != _confineScene)
            {
                _confineScene = scene.handle; // the scene's name is read once per scene, not every frame (it allocates)
                _inMatch = scene.name != GameFlow.MainMenuScene;
            }

            CursorLockMode wanted = MouseConfinement.Wanted(s.MouseConfine, _inMatch, _focused) ? CursorLockMode.Confined : CursorLockMode.None;
            if (Cursor.lockState != wanted)
            {
                Cursor.lockState = wanted;
            }
        }

        /// <summary>The menus' fonts now: the original's, or the clear one when its option is on.</summary>
        public IGameFonts Fonts => FontsFor(_clearFontOn);

        private IGameFonts FontsFor(bool clear)
        {
            _clearFontOn = clear;
            return clear ? _clearFonts ??= new ClearFonts(GameAssets.Current.Fonts) : GameAssets.Current.Fonts;
        }

        private void ApplyFont()
        {
            if (Host != null && Binder.Settings.ClearFont != _clearFontOn)
            {
                Host.UseFonts(FontsFor(Binder.Settings.ClearFont));
            }
        }

        private ClearFonts _clearFonts;
        private bool _clearFontOn;

        // PR B: the options' theme reaches the menus at once (the match's HUD follows it in the viewer).
        private void ApplyTheme()
        {
            string name = MatchHudInstaller.ThemeFor(Binder.Settings.Theme);
            if (name == _themeName || Host == null)
            {
                return;
            }

            _themeName = name;
            HudTheme theme = MatchHudInstaller.LoadTheme(name);
            HudAtlas old = _atlas;
            _atlas = HudAtlas.Build(theme.Sprites, theme.Filter);
            Host.UseAtlas(_atlas);
            old?.Dispose();
        }

        private void OnSettingsChanged() => _themeDirty = true;

        private string _themeName;
        private bool _themeDirty;
        private bool _focused = true;
        private int _confineScene = -1;
        private bool _inMatch;

        private void OnDestroy()
        {
            Binder?.Save();
            if (_console != null)
            {
                QFSW.QC.QuantumRegistry.DeregisterObject(_console);
            }

            if (Binder != null)
            {
                Binder.Changed -= OnSettingsChanged;
            }

            Cursor.lockState = CursorLockMode.None;
            Skirmish.Dispose();
            Saves.Dispose();
            Rebind?.Dispose();
            _controls?.Dispose();
            Host?.Dispose();
            _clearFonts?.Dispose();
            _atlas?.Dispose();
            GameFlow.Forget(this);
        }

        private QFSW.QC.QuantumConsole _quantumConsole;
        private int _nextConsoleSearch;

        // The console types while open: its keys are not the menus' (QuantumConsole.Instance is null outside singleton mode).
        private bool ConsoleOpen()
        {
            if (_quantumConsole == null && Time.frameCount >= _nextConsoleSearch)
            {
                _nextConsoleSearch = Time.frameCount + 60;
                _quantumConsole = FindAnyObjectByType<QFSW.QC.QuantumConsole>(FindObjectsInactive.Include);
            }

            return _quantumConsole != null && _quantumConsole.IsActive;
        }

        private static Populous.Data.Ui.Credits LoadCredits()
        {
            try
            {
                return BakedContentReader.ReadCredits();
            }
            catch (System.IO.IOException e)
            {
                Debug.LogWarning("[Menus] no credits (" + e.Message + "): run Populous > Bake content.");
            }
            catch (ContentFormatException e)
            {
                Debug.LogWarning("[Menus] malformed credits (" + e.Message + ").");
            }
            catch (BinJson2.BJFormatException e)
            {
                Debug.LogWarning("[Menus] malformed credits (" + e.Message + ").");
            }

            return Populous.Data.Ui.Credits.Empty;
        }

        private static ScreenCatalog LoadScreens()
        {
            try
            {
                return BakedContentReader.ReadScreens();
            }
            catch (System.IO.IOException e)
            {
                Debug.LogWarning("[Menus] no screens (" + e.Message + "): run Populous > Bake content.");
            }
            catch (ContentFormatException e)
            {
                Debug.LogWarning("[Menus] malformed screens (" + e.Message + ").");
            }
            catch (BinJson2.BJFormatException e)
            {
                Debug.LogWarning("[Menus] malformed screens (" + e.Message + ").");
            }
            catch (System.ArgumentException e)
            {
                Debug.LogWarning("[Menus] malformed screens (" + e.Message + ").");
            }

            return new ScreenCatalog(new List<ScreenDef>());
        }
    }
}
