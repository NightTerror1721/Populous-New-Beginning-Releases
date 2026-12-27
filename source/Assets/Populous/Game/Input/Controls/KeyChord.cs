using System;
using System.Text;

namespace Populous.Input.Controls
{
    /// <summary>
    /// One key of an action with the modifiers it needs (at most two of Shift / Ctrl / Alt, either side): <c>Ctrl+L</c>.
    /// A key is an Input System control path (<c>&lt;Keyboard&gt;/l</c>, by physical position). Empty: the slot has no key.
    /// Saved as a token, the modifiers first: <c>ctrl+shift+&lt;Keyboard&gt;/l</c>.
    /// </summary>
    public readonly struct KeyChord : IEquatable<KeyChord>
    {
        /// <summary>The paths of the modifiers in a composite, either side of the keyboard.</summary>
        public const string ShiftPath = "<Keyboard>/shift";

        /// <inheritdoc cref="ShiftPath"/>
        public const string CtrlPath = "<Keyboard>/ctrl";

        /// <inheritdoc cref="ShiftPath"/>
        public const string AltPath = "<Keyboard>/alt";

        /// <summary>A chord of <paramref name="path"/> with <paramref name="modifiers"/> (a third modifier is dropped: Alt).</summary>
        public KeyChord(string path, ModifierKeys modifiers)
        {
            Path = string.IsNullOrEmpty(path) ? null : path;
            Modifiers = Path == null ? ModifierKeys.None : Limit(modifiers);
        }

        /// <summary>The key's control path, or null when the slot is empty.</summary>
        public string Path { get; }

        /// <summary>The modifiers held with it.</summary>
        public ModifierKeys Modifiers { get; }

        /// <summary>No key.</summary>
        public bool IsEmpty => Path == null;

        /// <summary>The number of modifiers (0–2).</summary>
        public int ModifierCount => Count(Modifiers);

        /// <summary>No key.</summary>
        public static KeyChord None => default;

        /// <summary>The same key without modifiers.</summary>
        public KeyChord Plain => new KeyChord(Path, ModifierKeys.None);

        /// <summary>True when both name the same key (paths compared without case) and the same modifiers.</summary>
        public bool Equals(KeyChord other) =>
            Modifiers == other.Modifiers && string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is KeyChord other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() =>
            ((Path != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(Path) : 0) * 7) ^ (int)Modifiers;

        /// <summary>Equal chords.</summary>
        public static bool operator ==(KeyChord a, KeyChord b) => a.Equals(b);

        /// <summary>Different chords.</summary>
        public static bool operator !=(KeyChord a, KeyChord b) => !a.Equals(b);

        /// <summary>The saved form: <c>ctrl+&lt;Keyboard&gt;/l</c>; "" when empty.</summary>
        public string ToToken()
        {
            if (IsEmpty)
            {
                return string.Empty;
            }

            var b = new StringBuilder();
            if ((Modifiers & ModifierKeys.Shift) != 0)
            {
                b.Append("shift+");
            }

            if ((Modifiers & ModifierKeys.Ctrl) != 0)
            {
                b.Append("ctrl+");
            }

            if ((Modifiers & ModifierKeys.Alt) != 0)
            {
                b.Append("alt+");
            }

            return b.Append(Path).ToString();
        }

        /// <summary>Reads <see cref="ToToken"/>'s form ("" = empty); false when it does not read.</summary>
        public static bool TryParse(string token, out KeyChord chord)
        {
            chord = None;
            if (string.IsNullOrEmpty(token))
            {
                return true;
            }

            var modifiers = ModifierKeys.None;
            int at = 0;
            while (true)
            {
                if (Prefix(token, at, "shift+"))
                {
                    modifiers |= ModifierKeys.Shift;
                    at += 6;
                }
                else if (Prefix(token, at, "ctrl+"))
                {
                    modifiers |= ModifierKeys.Ctrl;
                    at += 5;
                }
                else if (Prefix(token, at, "alt+"))
                {
                    modifiers |= ModifierKeys.Alt;
                    at += 4;
                }
                else
                {
                    break;
                }
            }

            string path = token.Substring(at);
            if (path.Length < 3 || path[0] != '<' || path.IndexOf('>') < 2 || path.IndexOf('/') < 0)
            {
                return false;
            }

            chord = new KeyChord(path, modifiers);
            return true;
        }

        /// <summary>The control path of a modifier (one flag).</summary>
        public static string PathOf(ModifierKeys modifier) => modifier switch
        {
            ModifierKeys.Shift => ShiftPath,
            ModifierKeys.Ctrl => CtrlPath,
            ModifierKeys.Alt => AltPath,
            _ => null,
        };

        /// <summary>The modifier a composite part's path names (<c>&lt;Keyboard&gt;/leftCtrl</c> counts as Ctrl), or none.</summary>
        public static ModifierKeys ModifierOf(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return ModifierKeys.None;
            }

            string p = path.ToLowerInvariant();
            if (p.EndsWith("shift", StringComparison.Ordinal))
            {
                return ModifierKeys.Shift;
            }

            if (p.EndsWith("ctrl", StringComparison.Ordinal))
            {
                return ModifierKeys.Ctrl;
            }

            return p.EndsWith("alt", StringComparison.Ordinal) ? ModifierKeys.Alt : ModifierKeys.None;
        }

        /// <inheritdoc/>
        public override string ToString() => ToToken();

        private static bool Prefix(string s, int at, string prefix) =>
            string.Compare(s, at, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0;

        private static int Count(ModifierKeys m)
        {
            int count = 0;
            for (int bits = (int)m & 7; bits != 0; bits &= bits - 1)
            {
                count++;
            }

            return count;
        }

        // Two modifiers at most (the Input System's TwoModifiers composite): with all three held, Alt goes.
        private static ModifierKeys Limit(ModifierKeys m) => Count(m) > 2 ? m & ~ModifierKeys.Alt : m;
    }
}
