using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Populous.Input.Controls
{
    /// <summary>
    /// The keys of every rebindable action of a control asset (plan F13.9, key map K-plan PR C): up to <see cref="Slots"/>
    /// chords per action, each a plain binding or a <c>OneModifier</c> / <c>TwoModifiers</c> composite, written straight into
    /// the asset's bindings (the Input System's overrides cannot add or remove composites). The defaults are the asset's own
    /// bindings when this is built. Saved as one line of only the actions that differ from them (<see cref="Save"/>); the
    /// older settings (Input System override JSON) still load.
    /// </summary>
    public sealed class KeyBindings
    {
        /// <summary>Keys per action.</summary>
        public const int Slots = 2;

        /// <summary>The first word of the saved form.</summary>
        public const string FormatTag = "keys2";

        private const string Group = "Keyboard&Mouse";

        private readonly InputActionAsset _asset;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Dictionary<string, Entry> _byPath = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _paths = new List<string>();

        /// <summary>The keys of <paramref name="asset"/>'s rebindable actions (<see cref="KeyBindingCatalog"/>); its bindings now are the defaults.</summary>
        public KeyBindings(InputActionAsset asset)
        {
            _asset = asset ?? throw new ArgumentNullException(nameof(asset));
            foreach (InputActionMap map in asset.actionMaps)
            {
                foreach (InputAction action in map.actions)
                {
                    string path = map.name + "/" + action.name;
                    if (!KeyBindingCatalog.IsRebindable(path) || !ReadChords(action, out KeyChord[] chords))
                    {
                        continue;
                    }

                    var entry = new Entry(path, action, KeyBindingCatalog.IsPlainOnly(path), chords);
                    _entries.Add(entry);
                    _byPath[path] = entry;
                    _paths.Add(path);
                }
            }
        }

        /// <summary>The asset.</summary>
        public InputActionAsset Asset => _asset;

        /// <summary>The rebindable actions, in the asset's order.</summary>
        public IReadOnlyList<string> Actions => _paths;

        /// <summary>True when <paramref name="action"/> is rebindable here.</summary>
        public bool Contains(string action) => action != null && _byPath.ContainsKey(action);

        /// <summary>True when <paramref name="action"/> takes keys without modifiers only (the game reads its modifiers itself).</summary>
        public bool IsPlainOnly(string action) => Find(action)?.PlainOnly ?? false;

        /// <summary>The chord in <paramref name="slot"/> of <paramref name="action"/> (empty when none or unknown).</summary>
        public KeyChord Get(string action, int slot)
        {
            Entry e = Find(action);
            return e != null && slot >= 0 && slot < Slots ? e.Current[slot] : KeyChord.None;
        }

        /// <summary>The default chord of a slot.</summary>
        public KeyChord DefaultOf(string action, int slot)
        {
            Entry e = Find(action);
            return e != null && slot >= 0 && slot < Slots ? e.Defaults[slot] : KeyChord.None;
        }

        /// <summary>
        /// Puts <paramref name="chord"/> in a slot (empty clears it; a plain-only action drops the modifiers; the same chord in
        /// the action's other slot is cleared). False when the action or slot is unknown.
        /// </summary>
        public bool Set(string action, int slot, KeyChord chord)
        {
            Entry e = Find(action);
            if (e == null || slot < 0 || slot >= Slots)
            {
                return false;
            }

            if (e.PlainOnly)
            {
                chord = chord.Plain;
            }

            e.Current[slot] = chord;
            for (int i = 0; i < Slots; i++)
            {
                if (i != slot && !chord.IsEmpty && e.Current[i] == chord)
                {
                    e.Current[i] = KeyChord.None;
                }
            }

            Write(e);
            return true;
        }

        /// <summary>Empties a slot.</summary>
        public bool Clear(string action, int slot) => Set(action, slot, KeyChord.None);

        /// <summary>Back to the default keys of <paramref name="action"/>.</summary>
        public void Reset(string action)
        {
            Entry e = Find(action);
            if (e != null)
            {
                Array.Copy(e.Defaults, e.Current, Slots);
                Write(e);
            }
        }

        /// <summary>Every action back to its default keys.</summary>
        public void ResetAll()
        {
            foreach (Entry e in _entries)
            {
                if (!Same(e.Current, e.Defaults))
                {
                    Array.Copy(e.Defaults, e.Current, Slots);
                    Write(e);
                }
            }
        }

        /// <summary>Every action back to its default keys but those of <paramref name="scheme"/>, which take its keys.</summary>
        public void Use(KeyScheme scheme)
        {
            if (scheme == null)
            {
                throw new ArgumentNullException(nameof(scheme));
            }

            ResetAll();
            foreach (string action in scheme.Actions)
            {
                Entry e = Find(action);
                if (e == null)
                {
                    continue;
                }

                for (int i = 0; i < Slots; i++)
                {
                    e.Current[i] = scheme.Get(action, i);
                }

                Write(e);
            }
        }

        /// <summary>True while an action has the middle mouse button without modifiers: it does not drag the view then.</summary>
        public bool TakesMiddleButton { get; private set; }

        /// <summary>True when every action has its default keys.</summary>
        public bool AllDefault
        {
            get
            {
                foreach (Entry e in _entries)
                {
                    if (!Same(e.Current, e.Defaults))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// The other slots that <paramref name="chord"/> would clash with if put in <paramref name="action"/>: the same key with
        /// the same modifiers, or the same key at all where either action is plain-only (it reads Shift / Ctrl / Alt itself).
        /// Actions never read at once do not clash (<see cref="KeyBindingCatalog.NeverTogether"/>: playing and watching); the menus,
        /// the globe and the debug keys are not rebindable.
        /// </summary>
        public int ConflictsOf(string action, KeyChord chord, List<KeySlot> into)
        {
            into?.Clear();
            Entry self = Find(action);
            if (self == null || chord.IsEmpty)
            {
                return 0;
            }

            if (self.PlainOnly)
            {
                chord = chord.Plain;
            }

            int count = 0;
            foreach (Entry e in _entries)
            {
                if (e == self || KeyBindingCatalog.NeverTogether(self.Path, e.Path))
                {
                    continue;
                }

                for (int i = 0; i < Slots; i++)
                {
                    KeyChord other = e.Current[i];
                    if (other.IsEmpty || !string.Equals(other.Path, chord.Path, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (other.Modifiers == chord.Modifiers || e.PlainOnly || self.PlainOnly)
                    {
                        into?.Add(new KeySlot(e.Path, i));
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// The saved form: <c>keys2|Selection/RepeatOrders=ctrl+&lt;Keyboard&gt;/l,|Camera/TiltUp=,</c>, only the actions
        /// whose keys differ from the defaults ("" when none do).
        /// </summary>
        public string Save()
        {
            StringBuilder b = null;
            foreach (Entry e in _entries)
            {
                if (Same(e.Current, e.Defaults))
                {
                    continue;
                }

                b ??= new StringBuilder(FormatTag);
                b.Append('|').Append(e.Path).Append('=');
                for (int i = 0; i < Slots; i++)
                {
                    if (i > 0)
                    {
                        b.Append(',');
                    }

                    b.Append(e.Current[i].ToToken());
                }
            }

            return b?.ToString() ?? string.Empty;
        }

        /// <summary>
        /// Loads <see cref="Save"/>'s form, or the older Input System override JSON; "" means the defaults. Unknown actions are
        /// skipped (a removed action). False, with every action back to its defaults, when it does not read.
        /// </summary>
        public bool Load(string text)
        {
            ResetAll();
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            text = text.Trim();
            if (text[0] == '{')
            {
                return LoadLegacy(text);
            }

            string[] parts = text.Split('|');
            if (parts[0] != FormatTag)
            {
                return false;
            }

            for (int p = 1; p < parts.Length; p++)
            {
                string part = parts[p];
                int eq = part.IndexOf('=');
                if (eq <= 0)
                {
                    ResetAll();
                    return false;
                }

                Entry e = Find(part.Substring(0, eq));
                string[] tokens = part.Substring(eq + 1).Split(',');
                if (tokens.Length != Slots)
                {
                    ResetAll();
                    return false;
                }

                var chords = new KeyChord[Slots];
                for (int i = 0; i < Slots; i++)
                {
                    if (!KeyChord.TryParse(tokens[i], out chords[i]))
                    {
                        ResetAll();
                        return false;
                    }
                }

                if (e == null)
                {
                    continue; // an action that no longer exists (or is no longer rebindable)
                }

                for (int i = 0; i < Slots; i++)
                {
                    e.Current[i] = e.PlainOnly ? chords[i].Plain : chords[i];
                }

                Write(e);
            }

            return true;
        }

        /// <summary>The keys of a slot as shown ("—" when empty).</summary>
        public string DisplayOf(string action, int slot)
        {
            KeyChord chord = Get(action, slot);
            return chord.IsEmpty ? "—" : Display(chord);
        }

        /// <summary>Every key of <paramref name="action"/> as shown, <c>Ctrl+L / F5</c> ("—" when none; null when unknown).</summary>
        public string DisplayOf(string action)
        {
            Entry e = Find(action);
            if (e == null)
            {
                return null;
            }

            string text = null;
            for (int i = 0; i < Slots; i++)
            {
                if (!e.Current[i].IsEmpty)
                {
                    text = text == null ? Display(e.Current[i]) : text + " / " + Display(e.Current[i]);
                }
            }

            return text ?? "—";
        }

        /// <summary>A chord as shown: <c>Ctrl+Shift+L</c>, the key named by the current keyboard layout when there is one.</summary>
        public static string Display(KeyChord chord)
        {
            if (chord.IsEmpty)
            {
                return "—";
            }

            string key = MouseButtons.NameOf(chord.Path);
            Keyboard keyboard = Keyboard.current;
            if (key == null && keyboard != null)
            {
                InputControl control = InputControlPath.TryFindControl(keyboard, chord.Path);
                key = control?.displayName;
            }

            if (string.IsNullOrEmpty(key))
            {
                key = InputControlPath.ToHumanReadableString(chord.Path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            }

            if (key != null && key.Length == 1)
            {
                key = key.ToUpperInvariant();
            }

            string mods = string.Empty;
            if ((chord.Modifiers & ModifierKeys.Ctrl) != 0)
            {
                mods += "Ctrl+";
            }

            if ((chord.Modifiers & ModifierKeys.Alt) != 0)
            {
                mods += "Alt+";
            }

            if ((chord.Modifiers & ModifierKeys.Shift) != 0)
            {
                mods += "Shift+";
            }

            return mods + key;
        }

        /// <summary>
        /// Lets a chord's composite take its key from a plain binding of the same key (<c>Shift+=</c> over <c>=</c>): the Input
        /// System's complexity-based shortcut resolution (it is off by default). Global for every map of the process (the
        /// menus and the globe too, where it is also wanted: Shift+Tab over Tab) and kept for the editor session; the game
        /// depends on it, so every owner of a control map calls it (idempotent).
        /// </summary>
        public static void UseShortcutResolution()
        {
            InputSettings settings = InputSystem.settings;
            if (settings != null && !settings.shortcutKeysConsumeInput)
            {
                settings.shortcutKeysConsumeInput = true;
            }
        }

        private Entry Find(string action) => action != null && _byPath.TryGetValue(action, out Entry e) ? e : null;

        // The older form (Input System override JSON of the first plain binding of each action). Read by action, not by
        // binding id: the ids change whenever an action's bindings are rewritten.
        private bool LoadLegacy(string json)
        {
            LegacyFile file;
            try
            {
                file = JsonUtility.FromJson<LegacyFile>(json);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (file?.bindings == null)
            {
                return false;
            }

            foreach (LegacyOverride o in file.bindings)
            {
                Entry e = o != null ? Find(o.action) : null;
                if (e == null || string.IsNullOrEmpty(o.path) || !o.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                for (int i = 0; i < Slots; i++)
                {
                    if (!e.Defaults[i].IsEmpty && e.Defaults[i].ModifierCount == 0)
                    {
                        e.Current[i] = new KeyChord(o.path, ModifierKeys.None);
                        Write(e);
                        break;
                    }
                }
            }

            return true;
        }

        // The action's chords from its bindings (overrides included): plain keys and modifier composites; false when it has
        // another kind (a 2D vector, a mouse control by default), which is not rebindable here.
        private static bool ReadChords(InputAction action, out KeyChord[] chords)
        {
            chords = new KeyChord[Slots];
            int slot = 0;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding b = bindings[i];
                KeyChord chord;
                if (b.isComposite)
                {
                    if (!IsModifierComposite(b.GetNameOfComposite()))
                    {
                        return false;
                    }

                    var mods = ModifierKeys.None;
                    string key = null;
                    while (i + 1 < bindings.Count && bindings[i + 1].isPartOfComposite)
                    {
                        i++;
                        InputBinding part = bindings[i];
                        string name = part.name ?? string.Empty;
                        if (name.StartsWith("modifier", StringComparison.OrdinalIgnoreCase))
                        {
                            mods |= KeyChord.ModifierOf(part.effectivePath);
                        }
                        else
                        {
                            key = part.effectivePath;
                        }
                    }

                    chord = new KeyChord(key, mods);
                }
                else if (b.isPartOfComposite)
                {
                    continue;
                }
                else
                {
                    chord = new KeyChord(b.effectivePath, ModifierKeys.None);
                }

                if (!chord.IsEmpty && !chord.Path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (slot < Slots)
                {
                    chords[slot++] = chord;
                }
            }

            return true;
        }

        private static bool IsModifierComposite(string name) =>
            string.Equals(name, "OneModifier", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "TwoModifiers", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "ButtonWithOneModifier", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "ButtonWithTwoModifiers", StringComparison.OrdinalIgnoreCase);

        // Rebuilds the action's bindings from its chords.
        private void Write(Entry e)
        {
            InputAction action = e.Action;
            bool enabled = action.enabled;
            if (enabled)
            {
                action.Disable();
            }

            while (action.bindings.Count > 0)
            {
                action.ChangeBinding(0).Erase();
            }

            foreach (KeyChord chord in e.Current)
            {
                if (chord.IsEmpty)
                {
                    continue;
                }

                if (chord.ModifierCount == 0)
                {
                    action.AddBinding(chord.Path, groups: Group);
                    continue;
                }

                ModifierKeys first = Lowest(chord.Modifiers);
                ModifierKeys second = chord.Modifiers & ~first;
                if (second == ModifierKeys.None)
                {
                    action.AddCompositeBinding("OneModifier")
                        .With("modifier", KeyChord.PathOf(first), Group)
                        .With("binding", chord.Path, Group);
                }
                else
                {
                    action.AddCompositeBinding("TwoModifiers")
                        .With("modifier1", KeyChord.PathOf(first), Group)
                        .With("modifier2", KeyChord.PathOf(second), Group)
                        .With("binding", chord.Path, Group);
                }
            }

            if (enabled)
            {
                action.Enable();
            }

            TakesMiddleButton = AnyHas(MouseButtons.Middle);
        }

        // True when an action has the plain control of path.
        private bool AnyHas(string path)
        {
            foreach (Entry e in _entries)
            {
                foreach (KeyChord chord in e.Current)
                {
                    if (chord.Modifiers == ModifierKeys.None && string.Equals(chord.Path, path, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static ModifierKeys Lowest(ModifierKeys m) =>
            (m & ModifierKeys.Shift) != 0 ? ModifierKeys.Shift : (m & ModifierKeys.Ctrl) != 0 ? ModifierKeys.Ctrl : m & ModifierKeys.Alt;

        private static bool Same(KeyChord[] a, KeyChord[] b)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        [Serializable]
        private sealed class LegacyFile
        {
            public LegacyOverride[] bindings = Array.Empty<LegacyOverride>();
        }

        [Serializable]
        private sealed class LegacyOverride
        {
            public string action = string.Empty;
            public string path = string.Empty;
        }

        private sealed class Entry
        {
            public Entry(string path, InputAction action, bool plainOnly, KeyChord[] defaults)
            {
                Path = path;
                Action = action;
                PlainOnly = plainOnly;
                Defaults = defaults;
                Current = (KeyChord[])defaults.Clone();
            }

            public string Path { get; }

            public InputAction Action { get; }

            public bool PlainOnly { get; }

            public KeyChord[] Defaults { get; }

            public KeyChord[] Current { get; }
        }
    }
}
