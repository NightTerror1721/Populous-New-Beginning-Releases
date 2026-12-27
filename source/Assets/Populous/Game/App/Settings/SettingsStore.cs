using System;
using System.IO;
using BinJson2;
using Populous.Data.Content;

namespace Populous.App.Settings
{
    /// <summary>
    /// Reads and writes <see cref="GameSettings"/> as a BinJson2 container (plan F13.9): format <c>populous.settings</c>, kind
    /// "PSET", version 3, file <c>settings.bjson</c> in the persistent data folder. A missing or unreadable file gives the
    /// defaults (the bad file is left for the player to look at until the next save); unknown keys are ignored (newer builds).
    /// </summary>
    public static class SettingsStore
    {
        /// <summary>File name.</summary>
        public const string FileName = "settings.bjson";

        /// <summary>Version written by this build.</summary>
        // 3: volumetricFog is off by default (a version 2 file wrote it on without the player choosing it, so it reads as off).
        public const int FormatVersion = 3; // 2: theme also drives the match HUD (a version 1 file's theme reads as modern), hudScale gone, mouseConfine

        /// <summary>Format name.</summary>
        public const string Format = "populous.settings";

        /// <summary>FourCC of the file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSET");

        /// <summary>The file's path in <paramref name="folder"/>.</summary>
        public static string PathIn(string folder) => Path.Combine(folder, FileName);

        /// <summary>The settings in <paramref name="path"/>, or the defaults; <paramref name="error"/> says why it fell back.</summary>
        public static GameSettings Load(string path, out string error)
        {
            error = null;
            if (!File.Exists(path))
            {
                return new GameSettings();
            }

            try
            {
                return FromBinary(File.ReadAllBytes(path));
            }
            catch (Exception e) when (e is IOException || e is ContentFormatException || e is UnauthorizedAccessException || e is BJFormatException)
            {
                error = e.Message;
                return new GameSettings();
            }
        }

        /// <summary>Writes <paramref name="settings"/> to <paramref name="path"/> (through a temporary file).</summary>
        public static void Save(GameSettings settings, string path)
        {
            byte[] bytes = ToBinary(settings);
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        /// <summary>The file's bytes.</summary>
        public static byte[] ToBinary(GameSettings s) => ContentContainer.Encode(ToDom(s ?? throw new ArgumentNullException(nameof(s))), Kind, FormatVersion);

        /// <summary>Settings from the file's bytes (clamped).</summary>
        public static GameSettings FromBinary(ReadOnlySpan<byte> bytes)
        {
            BJObject root = ContentContainer.Decode(bytes, Kind, ContentTrust.Untrusted);
            int version = ContentDocument.ReadVersion(root, Format, FormatVersion);
            var s = new GameSettings();
            BJObject g = DomFields.OptionalObject(root, "graphics", string.Empty);
            if (g != null)
            {
                s.Width = DomFields.OptionalInt(g, "width", "graphics", s.Width);
                s.Height = DomFields.OptionalInt(g, "height", "graphics", s.Height);
                s.WindowMode = DomFields.OptionalString(g, "windowMode", "graphics", s.WindowMode);
                s.VSync = DomFields.OptionalBool(g, "vsync", "graphics", s.VSync);
                s.FrameCap = DomFields.OptionalInt(g, "frameCap", "graphics", s.FrameCap);
                s.VolumetricFog = DomFields.OptionalBool(g, "volumetricFog", "graphics", s.VolumetricFog);
                s.PlanetTransition = DomFields.OptionalString(g, "planetTransition", "graphics", s.PlanetTransition);
                s.Footprints = DomFields.OptionalBool(g, "footprints", "graphics", s.Footprints);
            }

            BJObject a = DomFields.OptionalObject(root, "audio", string.Empty);
            if (a != null)
            {
                s.MasterVolume = DomFields.OptionalInt(a, "master", "audio", s.MasterVolume);
                s.MusicVolume = DomFields.OptionalInt(a, "music", "audio", s.MusicVolume);
                s.SoundVolume = DomFields.OptionalInt(a, "sound", "audio", s.SoundVolume);
                s.VoiceVolume = DomFields.OptionalInt(a, "voices", "audio", s.VoiceVolume);
                s.AmbienceVolume = DomFields.OptionalInt(a, "ambience", "audio", s.AmbienceVolume);
                s.MusicSet = DomFields.OptionalString(a, "musicSet", "audio", s.MusicSet);
                s.AudioProfile = DomFields.OptionalString(a, "profile", "audio", s.AudioProfile);
                s.MuteWhenUnfocused = DomFields.OptionalBool(a, "muteUnfocused", "audio", s.MuteWhenUnfocused);
            }

            BJObject c = DomFields.OptionalObject(root, "controls", string.Empty);
            if (c != null)
            {
                s.EdgeScroll = DomFields.OptionalBool(c, "edgeScroll", "controls", s.EdgeScroll);
                s.MouseConfine = DomFields.OptionalString(c, "mouseConfine", "controls", s.MouseConfine);
                s.CameraInertia = DomFields.OptionalString(c, "cameraInertia", "controls", s.CameraInertia);
                s.FlipRotation = DomFields.OptionalBool(c, "flipRotation", "controls", s.FlipRotation);
                s.SwapRotateMove = DomFields.OptionalBool(c, "swapRotateMove", "controls", s.SwapRotateMove);
                s.DoubleClickMs = DomFields.OptionalInt(c, "doubleClickMs", "controls", s.DoubleClickMs);
                s.Bindings = DomFields.OptionalString(c, "bindings", "controls", s.Bindings);
            }

            BJObject p = DomFields.OptionalObject(root, "gameplay", string.Empty);
            if (p != null)
            {
                s.KeepSelection = DomFields.OptionalBool(p, "keepSelection", "gameplay", s.KeepSelection);
                s.DestinationMarker = DomFields.OptionalBool(p, "destinationMarker", "gameplay", s.DestinationMarker);
                s.SpellTargetCell = DomFields.OptionalBool(p, "spellTargetCell", "gameplay", s.SpellTargetCell);
                s.GameSpeed = DomFields.OptionalInt(p, "gameSpeed", "gameplay", s.GameSpeed);
                s.AutosaveMinutes = DomFields.OptionalInt(p, "autosaveMinutes", "gameplay", s.AutosaveMinutes);
            }

            BJObject i = DomFields.OptionalObject(root, "interface", string.Empty);
            if (i != null)
            {
                s.Theme = DomFields.OptionalString(i, "theme", "interface", s.Theme);
                s.TooltipDelayMs = DomFields.OptionalInt(i, "tooltipDelayMs", "interface", s.TooltipDelayMs);
                s.Language = DomFields.OptionalString(i, "language", "interface", s.Language);
                s.MenuLight = DomFields.OptionalBool(i, "menuLight", "interface", s.MenuLight);
                s.CursorSize = DomFields.OptionalString(i, "cursorSize", "interface", s.CursorSize);
                s.InterfaceSize = DomFields.OptionalInt(i, "interfaceSize", "interface", s.InterfaceSize);
                s.ClearFont = DomFields.OptionalBool(i, "clearFont", "interface", s.ClearFont);
                s.UpdateNotice = DomFields.OptionalBool(i, "updateNotice", "interface", s.UpdateNotice);
            }

            if (version < 3)
            {
                s.VolumetricFog = false;
            }

            if (version < 2)
            {
                s.Theme = "modern"; // version 1's theme reached the menus only; the match always used Modern
            }

            s.Clamp();
            return s;
        }

        private static BJObject ToDom(GameSettings s)
        {
            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var g = new BJObject();
            g.Add("width", s.Width);
            g.Add("height", s.Height);
            g.Add("windowMode", s.WindowMode);
            g.Add("vsync", s.VSync);
            g.Add("frameCap", s.FrameCap);
            g.Add("volumetricFog", s.VolumetricFog);
            g.Add("planetTransition", s.PlanetTransition);
            g.Add("footprints", s.Footprints);
            root.Add("graphics", g);
            var a = new BJObject();
            a.Add("master", s.MasterVolume);
            a.Add("music", s.MusicVolume);
            a.Add("sound", s.SoundVolume);
            a.Add("voices", s.VoiceVolume);
            a.Add("ambience", s.AmbienceVolume);
            a.Add("musicSet", s.MusicSet ?? string.Empty);
            a.Add("profile", s.AudioProfile ?? string.Empty);
            a.Add("muteUnfocused", s.MuteWhenUnfocused);
            root.Add("audio", a);
            var c = new BJObject();
            c.Add("edgeScroll", s.EdgeScroll);
            c.Add("mouseConfine", s.MouseConfine);
            c.Add("cameraInertia", s.CameraInertia);
            c.Add("flipRotation", s.FlipRotation);
            c.Add("swapRotateMove", s.SwapRotateMove);
            c.Add("doubleClickMs", s.DoubleClickMs);
            c.Add("bindings", s.Bindings ?? string.Empty);
            root.Add("controls", c);
            var p = new BJObject();
            p.Add("keepSelection", s.KeepSelection);
            p.Add("destinationMarker", s.DestinationMarker);
            p.Add("spellTargetCell", s.SpellTargetCell);
            p.Add("gameSpeed", s.GameSpeed);
            p.Add("autosaveMinutes", s.AutosaveMinutes);
            root.Add("gameplay", p);
            var i = new BJObject();
            i.Add("theme", s.Theme);
            i.Add("tooltipDelayMs", s.TooltipDelayMs);
            i.Add("language", s.Language ?? string.Empty);
            i.Add("menuLight", s.MenuLight);
            i.Add("cursorSize", s.CursorSize);
            i.Add("interfaceSize", s.InterfaceSize);
            i.Add("clearFont", s.ClearFont);
            i.Add("updateNotice", s.UpdateNotice);
            root.Add("interface", i);
            return root;
        }
    }
}
