using System;

namespace Populous.App.Settings
{
    /// <summary>
    /// The player's options (plan F13.9), saved in <c>settings.bjson</c> by <see cref="SettingsStore"/> and shown by the
    /// <c>options</c> screen through the menu binding (<see cref="SettingsBinder"/>). Integers and names only (the binding's
    /// types); every field has a default and a range, applied on load.
    /// </summary>
    public sealed class GameSettings
    {
        /// <summary>Window modes.</summary>
        public static readonly string[] WindowModes = { "fullscreen", "borderless", "windowed" };

        /// <summary>HUD themes, menus and match alike (modern by default, the match's look so far).</summary>
        public static readonly string[] Themes = { "modern", "classic" };

        /// <summary>When the pointer is kept inside the window (<see cref="MouseConfine"/>).</summary>
        public static readonly string[] MouseConfineModes = { "match", "always", "never" };

        /// <summary>Accepted <see cref="CameraInertia"/> values.</summary>
        public static readonly string[] CameraInertias = { "short", "none", "original" };

        /// <summary>Accepted <see cref="CursorSize"/> values.</summary>
        public static readonly string[] CursorSizes = { "auto", "1", "2", "3" };

        /// <summary>Smallest <see cref="InterfaceSize"/>, percent.</summary>
        public const int MinInterfaceSize = 60;

        /// <summary>Accepted <see cref="PlanetTransition"/> values.</summary>
        public static readonly string[] PlanetTransitions = { "full", "soft", "none" };

        /// <summary>Accepted <see cref="AudioProfile"/> values.</summary>
        public static readonly string[] AudioProfiles = { "modern", "classic" };

        /// <summary>Accepted <see cref="MusicSet"/> values (the original's sets; a mod's set name is kept as written).</summary>
        public static readonly string[] MusicSets = { "original15", "originalTB" };

        // Graphics.

        /// <summary>Resolution width, px (0 = the desktop's).</summary>
        public int Width { get; set; }

        /// <summary>Resolution height, px (0 = the desktop's).</summary>
        public int Height { get; set; }

        /// <summary>One of <see cref="WindowModes"/>.</summary>
        public string WindowMode { get; set; } = "borderless";

        /// <summary>Vertical sync.</summary>
        public bool VSync { get; set; } = true;

        /// <summary>Frame cap, fps (0 = none).</summary>
        public int FrameCap { get; set; }

        /// <summary>The black fog of war is a volume of moving clouds; off (the default) = only the flat black land under
        /// it.</summary>
        public bool VolumetricFog { get; set; }

        /// <summary>People leave footprints on the land they walk on (the original's <c>FE_OPT_FOOTSTEPS</c>, on by default).</summary>
        public bool Footprints { get; set; } = true;

        // Audio (0–100, used by F14).

        /// <summary>Master volume.</summary>
        public int MasterVolume { get; set; } = 100;

        /// <summary>Music volume.</summary>
        public int MusicVolume { get; set; } = 70;

        /// <summary>Sound effects volume (the interface's sounds follow it).</summary>
        public int SoundVolume { get; set; } = 80;

        /// <summary>People's voices volume (F14.10, Q5).</summary>
        public int VoiceVolume { get; set; } = 80;

        /// <summary>Ambience volume (F14.10, Q5).</summary>
        public int AmbienceVolume { get; set; } = 80;

        /// <summary>Music set (<c>audio.json</c> music sets; Q6: the 1.5's model by default, the original's drums
        /// second).</summary>
        public string MusicSet { get; set; } = "original15";

        /// <summary>Mix profile: modern (32 voices, equal-power pan) or classic (10 voices, the original's pan) (Q2, Q3).</summary>
        public string AudioProfile { get; set; } = "modern";

        /// <summary>Silence while the window has no focus.</summary>
        public bool MuteWhenUnfocused { get; set; }

        // Controls.

        /// <summary>The camera scrolls at the screen edges.</summary>
        public bool EdgeScroll { get; set; } = true;

        /// <summary>One of <see cref="MouseConfineModes"/>: the pointer cannot leave the window during a match, always or never.</summary>
        public string MouseConfine { get; set; } = "match";

        /// <summary>One of <see cref="CameraInertias"/>: how long the camera goes on after a key is released (short).</summary>
        public string CameraInertia { get; set; } = "short";

        /// <summary>The turn keys turn the other way (the original's Flip Rotation).</summary>
        public bool FlipRotation { get; set; }

        /// <summary>The turn keys move sideways and turn with Ctrl held (the original's Swap Rotate/Move).</summary>
        public bool SwapRotateMove { get; set; }

        /// <summary>Double-click time, ms.</summary>
        public int DoubleClickMs { get; set; } = 300;

        /// <summary>The Input System binding overrides (JSON), or empty.</summary>
        public string Bindings { get; set; } = string.Empty;

        // Gameplay.

        /// <summary>Units stay selected after an order.</summary>
        public bool KeepSelection { get; set; } = true;

        /// <summary>The destination marker shows where an order goes.</summary>
        public bool DestinationMarker { get; set; } = true;

        /// <summary>While a spell is chosen, the cell it will land on is outlined on the ground (off by default: the original marks nothing).</summary>
        public bool SpellTargetCell { get; set; }

        /// <summary>Game speed multiplier at the start of a match (1 = normal).</summary>
        public int GameSpeed { get; set; } = 1;

        /// <summary>Minutes between autosaves, 0 = off (plan F17.3 A2: off / 5 / 10 / 15).</summary>
        public int AutosaveMinutes { get; set; } = 10;

        // Interface.

        /// <summary>One of <see cref="Themes"/>.</summary>
        public string Theme { get; set; } = "modern";

        /// <summary>Delay before a panel button's tooltip shows, ms (the HUD's former fixed 1 s by default).</summary>
        public int TooltipDelayMs { get; set; } = 1000;

        /// <summary>Language code ("" = the system's).</summary>
        public string Language { get; set; } = string.Empty;

        /// <summary>The front end's cursor light and moving shadows (D19); off = plain shadows.</summary>
        public bool MenuLight { get; set; } = true;

        /// <summary>One of <see cref="PlanetTransitions"/>: how the view of the planet comes and goes.</summary>
        public string PlanetTransition { get; set; } = "full";

        /// <summary>One of <see cref="CursorSizes"/>: the pointer's size, by the screen's height or fixed.</summary>
        public string CursorSize { get; set; } = "auto";

        /// <summary><see cref="CursorSize"/> as a number: 0 automatic, else the size.</summary>
        public int CursorSizeStep => Math.Max(0, Array.IndexOf(CursorSizes, CursorSize));

        /// <summary>Size of a match's panel and notices, percent of the full one (<see cref="MinInterfaceSize"/> … 100).</summary>
        public int InterfaceSize { get; set; } = 100;

        /// <summary>The menus use a modern font instead of the original's.</summary>
        public bool ClearFont { get; set; }

        /// <summary>The main menu says when a newer version is out (asked on the web once per run); off = the game never asks.</summary>
        public bool UpdateNotice { get; set; } = true;

        /// <summary>Brings every field into its range (after a load).</summary>
        public void Clamp()
        {
            Width = Math.Max(0, Math.Min(16384, Width));
            Height = Math.Max(0, Math.Min(16384, Height));
            if (Width < 640 || Height < 480) // 0 = the desktop's; anything smaller than the original's 640 × 480 too
            {
                Width = Height = 0;
            }

            WindowMode = OneOf(WindowMode, WindowModes);
            FrameCap = FrameCap <= 0 ? 0 : Math.Max(30, Math.Min(500, FrameCap));
            MasterVolume = Percent(MasterVolume);
            MusicVolume = Percent(MusicVolume);
            SoundVolume = Percent(SoundVolume);
            VoiceVolume = Percent(VoiceVolume);
            AmbienceVolume = Percent(AmbienceVolume);
            AudioProfile = OneOf(AudioProfile, AudioProfiles);
            MusicSet = string.IsNullOrEmpty(MusicSet) ? MusicSets[0] : MusicSet;
            MouseConfine = OneOf(MouseConfine, MouseConfineModes);
            PlanetTransition = OneOf(PlanetTransition, PlanetTransitions);
            CameraInertia = OneOf(CameraInertia, CameraInertias);
            DoubleClickMs = Math.Max(100, Math.Min(1000, DoubleClickMs));
            Bindings ??= string.Empty;
            GameSpeed = Math.Max(1, Math.Min(4, GameSpeed));
            AutosaveMinutes = AutosaveMinutes <= 0 ? 0 : AutosaveMinutes <= 5 ? 5 : AutosaveMinutes <= 10 ? 10 : 15;
            Theme = OneOf(Theme, Themes);
            CursorSize = OneOf(CursorSize, CursorSizes);
            InterfaceSize = Math.Max(MinInterfaceSize, Math.Min(100, InterfaceSize));
            TooltipDelayMs = Math.Max(0, Math.Min(3000, TooltipDelayMs));
            Language ??= string.Empty;
        }

        /// <summary>A copy.</summary>
        public GameSettings Clone() => (GameSettings)MemberwiseClone();

        private static int Percent(int v) => Math.Max(0, Math.Min(100, v));

        private static string OneOf(string value, string[] allowed) => Array.IndexOf(allowed, value) >= 0 ? value : allowed[0];
    }
}
