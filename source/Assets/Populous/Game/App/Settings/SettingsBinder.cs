using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Input.Controls;
using Populous.UI.Menus;
using Populous.UI.Text;
using UnityEngine;

namespace Populous.App.Settings
{
    /// <summary>
    /// Puts <see cref="GameSettings"/> into the menu binding under the paths the <c>options</c> screen uses (plan F13.9),
    /// applies what the engine owns (resolution, window mode, vsync, frame cap, language) and saves the file when the options
    /// close. Key binds are texts <c>key.&lt;map&gt;/&lt;action&gt;#&lt;slot&gt;</c> rebound through <see cref="KeyBindingsBinder"/>.
    /// </summary>
    public sealed class SettingsBinder
    {
        /// <summary>Languages offered ("" = the system's).</summary>
        public static readonly string[] Languages = { "", "en", "fr", "de", "it", "es", "sv", "nl", "pl", "ru", "pt", "ja" };

        private static readonly string[] FrameCaps = { "0", "30", "60", "120", "144", "240" };
        private static readonly string[] Speeds = { "1", "2", "3", "4" };
        private static readonly string[] Autosaves = { "0", "5", "10", "15" };

        private readonly string _path;
        private readonly List<string> _resolutions = new List<string>();
        private ITextSource _text;
        private KeyBindingsBinder _keys;

        /// <summary>A binder of <paramref name="settings"/>, saved to <paramref name="path"/> (null: never saved).</summary>
        public SettingsBinder(GameSettings settings, string path)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _path = path;
        }

        /// <summary>The settings.</summary>
        public GameSettings Settings { get; }

        /// <summary>True when something changed since the last save.</summary>
        public bool Dirty { get; private set; }

        /// <summary>Raised after every change (the match copies gameplay values, reapplies key overrides).</summary>
        public event Action Changed;

        /// <summary>Opens a menu screen by id (the key clash dialog).</summary>
        public Func<string, bool> OpenScreen { get; set; }

        /// <summary>Registers the paths in <paramref name="binding"/> and the actions in <paramref name="actions"/>.</summary>
        public void Register(SettingBinding binding, ActionRegistry actions, ITextSource text, RebindService rebind)
        {
            _text = text;
            ListResolutions();
            binding.RegisterChoice("graphics.resolution", () => Settings.Width == 0 ? "desktop" : Settings.Width + "x" + Settings.Height, SetResolution,
                () => _resolutions);
            binding.RegisterChoice("graphics.windowMode", () => Settings.WindowMode, v => Set(() => Settings.WindowMode = v, true),
                () => GameSettings.WindowModes);
            binding.RegisterBool("graphics.vsync", () => Settings.VSync, v => Set(() => Settings.VSync = v, true));
            binding.RegisterChoice("graphics.frameCap", () => Settings.FrameCap.ToString(CultureInfo.InvariantCulture),
                v => Set(() => Settings.FrameCap = Parse(v), true), () => FrameCaps);
            binding.RegisterBool("graphics.volumetricFog", () => Settings.VolumetricFog, v => Set(() => Settings.VolumetricFog = v, false));
            binding.RegisterChoice("graphics.planetTransition", () => Settings.PlanetTransition, v => Set(() => Settings.PlanetTransition = v, false),
                () => GameSettings.PlanetTransitions);
            binding.RegisterBool("graphics.footprints", () => Settings.Footprints, v => Set(() => Settings.Footprints = v, false));
            binding.RegisterInt("audio.master", () => Settings.MasterVolume, v => Set(() => Settings.MasterVolume = v, false));
            binding.RegisterInt("audio.music", () => Settings.MusicVolume, v => Set(() => Settings.MusicVolume = v, false));
            binding.RegisterInt("audio.sound", () => Settings.SoundVolume, v => Set(() => Settings.SoundVolume = v, false));
            binding.RegisterInt("audio.voices", () => Settings.VoiceVolume, v => Set(() => Settings.VoiceVolume = v, false));
            binding.RegisterInt("audio.ambience", () => Settings.AmbienceVolume, v => Set(() => Settings.AmbienceVolume = v, false));
            binding.RegisterChoice("audio.musicSet", () => Settings.MusicSet, v => Set(() => Settings.MusicSet = v, false), () => GameSettings.MusicSets);
            binding.RegisterChoice("audio.profile", () => Settings.AudioProfile, v => Set(() => Settings.AudioProfile = v, false), () => GameSettings.AudioProfiles);
            binding.RegisterBool("audio.muteUnfocused", () => Settings.MuteWhenUnfocused, v => Set(() => Settings.MuteWhenUnfocused = v, false));
            binding.RegisterBool("controls.edgeScroll", () => Settings.EdgeScroll, v => Set(() => Settings.EdgeScroll = v, false));
            binding.RegisterChoice("controls.mouseConfine", () => Settings.MouseConfine, v => Set(() => Settings.MouseConfine = v, false),
                () => GameSettings.MouseConfineModes);
            binding.RegisterChoice("controls.cameraInertia", () => Settings.CameraInertia, v => Set(() => Settings.CameraInertia = v, false),
                () => GameSettings.CameraInertias);
            binding.RegisterBool("controls.flipRotation", () => Settings.FlipRotation, v => Set(() => Settings.FlipRotation = v, false));
            binding.RegisterBool("controls.swapRotateMove", () => Settings.SwapRotateMove, v => Set(() => Settings.SwapRotateMove = v, false));
            binding.RegisterInt("controls.doubleClick", () => Settings.DoubleClickMs, v => Set(() => Settings.DoubleClickMs = v, false));
            binding.RegisterBool("gameplay.keepSelection", () => Settings.KeepSelection, v => Set(() => Settings.KeepSelection = v, false));
            binding.RegisterBool("gameplay.destinationMarker", () => Settings.DestinationMarker, v => Set(() => Settings.DestinationMarker = v, false));
            binding.RegisterBool("gameplay.spellTargetCell", () => Settings.SpellTargetCell, v => Set(() => Settings.SpellTargetCell = v, false));
            binding.RegisterChoice("gameplay.gameSpeed", () => Settings.GameSpeed.ToString(CultureInfo.InvariantCulture),
                v => Set(() => Settings.GameSpeed = Parse(v), false), () => Speeds);
            binding.RegisterChoice("gameplay.autosave", () => Settings.AutosaveMinutes.ToString(CultureInfo.InvariantCulture),
                v => Set(() => Settings.AutosaveMinutes = Parse(v), false), () => Autosaves);
            binding.RegisterChoice("interface.theme", () => Settings.Theme, v => Set(() => Settings.Theme = v, false), () => GameSettings.Themes);
            binding.RegisterInt("interface.tooltipDelay", () => Settings.TooltipDelayMs, v => Set(() => Settings.TooltipDelayMs = v, false));
            binding.RegisterChoice("interface.language", () => Settings.Language, v => Set(() => Settings.Language = v, true), () => Languages);
            binding.RegisterBool("interface.menuLight", () => Settings.MenuLight, v => Set(() => Settings.MenuLight = v, false));
            binding.RegisterChoice("interface.cursorSize", () => Settings.CursorSize, v => Set(() => Settings.CursorSize = v, false),
                () => GameSettings.CursorSizes);
            binding.RegisterInt("interface.size", () => Settings.InterfaceSize, v => Set(() => Settings.InterfaceSize = v, false));
            binding.RegisterBool("interface.clearFont", () => Settings.ClearFont, v => Set(() => Settings.ClearFont = v, false));
            binding.RegisterBool("interface.updateNotice", () => Settings.UpdateNotice, v => Set(() => Settings.UpdateNotice = v, false));
            if (rebind != null)
            {
                _keys = new KeyBindingsBinder(rebind, v => Set(() => Settings.Bindings = v, false)) { OpenScreen = id => OpenScreen != null && OpenScreen(id) };
                _keys.Register(binding, actions, text);
            }

            actions.Register("options.close", (c, arg) =>
            {
                Save();
                c.Stack.Back();
            });
        }

        /// <summary>Starts rebinding the slot of key-bind path <paramref name="bind"/> (<c>key.Map/Action#slot</c>).</summary>
        public void Rebind(string bind) => _keys?.Rebind(bind);

        /// <summary>Applies everything the engine owns.</summary>
        public void ApplyAll()
        {
            ApplyDisplay();
            ApplyLanguage();
            if (_keys != null && !_keys.Load(Settings.Bindings))
            {
                Settings.Bindings = string.Empty; // unreadable keys: back to the defaults, saved so
                Dirty = true;
            }
        }

        /// <summary>Sets the "stay selected" option (the match's Shift + L) as its menu toggle does.</summary>
        public void SetKeepSelection(bool on) => Set(() => Settings.KeepSelection = on, false);

        /// <summary>Saves the file when something changed.</summary>
        public void Save()
        {
            if (!Dirty || _path == null)
            {
                return;
            }

            try
            {
                SettingsStore.Save(Settings, _path);
                Dirty = false;
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Settings] could not save " + _path + ": " + e.Message);
            }
        }

        private void Set(Action change, bool apply)
        {
            change();
            Settings.Clamp();
            Dirty = true;
            if (apply)
            {
                ApplyDisplay();
                ApplyLanguage();
            }

            Changed?.Invoke();
        }

        private void SetResolution(string value)
        {
            Set(() =>
            {
                int x = value != null ? value.IndexOf('x') : -1;
                if (x <= 0)
                {
                    Settings.Width = Settings.Height = 0;
                    return;
                }

                Settings.Width = Parse(value.Substring(0, x));
                Settings.Height = Parse(value.Substring(x + 1));
            }, true);
        }

        private void ApplyDisplay()
        {
            QualitySettings.vSyncCount = Settings.VSync ? 1 : 0;
            Application.targetFrameRate = Settings.FrameCap > 0 ? Settings.FrameCap : -1;
            if (Application.isEditor)
            {
                return; // the editor's game view owns its size
            }

            FullScreenMode mode = Settings.WindowMode == "fullscreen" ? FullScreenMode.ExclusiveFullScreen
                : Settings.WindowMode == "windowed" ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            int w = Settings.Width > 0 ? Settings.Width : Display.main.systemWidth;
            int h = Settings.Height > 0 ? Settings.Height : Display.main.systemHeight;
            if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode)
            {
                Screen.SetResolution(w, h, mode);
            }
        }

        private void ApplyLanguage()
        {
            if (_text == null)
            {
                return;
            }

            string lang = string.IsNullOrEmpty(Settings.Language) ? SystemLanguage() : Settings.Language;
            if (_text.Language != lang && !_text.SetLanguage(lang))
            {
                _text.SetLanguage("en");
            }
        }

        private static string SystemLanguage()
        {
            switch (Application.systemLanguage)
            {
                case UnityEngine.SystemLanguage.Spanish:
                    return "es";
                case UnityEngine.SystemLanguage.French:
                    return "fr";
                case UnityEngine.SystemLanguage.German:
                    return "de";
                case UnityEngine.SystemLanguage.Italian:
                    return "it";
                case UnityEngine.SystemLanguage.Swedish:
                    return "sv";
                case UnityEngine.SystemLanguage.Dutch:
                    return "nl";
                case UnityEngine.SystemLanguage.Polish:
                    return "pl";
                case UnityEngine.SystemLanguage.Russian:
                    return "ru";
                case UnityEngine.SystemLanguage.Portuguese:
                    return "pt";
                case UnityEngine.SystemLanguage.Japanese:
                    return "ja";
                default:
                    return "en";
            }
        }

        private void ListResolutions()
        {
            _resolutions.Clear();
            _resolutions.Add("desktop");
            foreach (Resolution r in Screen.resolutions)
            {
                string s = r.width + "x" + r.height;
                if (!_resolutions.Contains(s))
                {
                    _resolutions.Add(s);
                }
            }

            if (Settings.Width > 0 && !_resolutions.Contains(Settings.Width + "x" + Settings.Height))
            {
                _resolutions.Add(Settings.Width + "x" + Settings.Height);
            }
        }

        private static int Parse(string v) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
    }
}
