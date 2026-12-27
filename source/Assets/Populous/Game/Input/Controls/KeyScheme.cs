using System.Collections.Generic;

namespace Populous.Input.Controls
{
    /// <summary>
    /// A ready-made set of keys: the actions whose keys differ from the defaults, put in with <see cref="KeyBindings.Use"/>.
    /// </summary>
    public sealed class KeyScheme
    {
        private readonly Dictionary<string, string[]> _keys;

        private KeyScheme(Dictionary<string, string[]> keys) => _keys = keys;

        /// <summary>
        /// W / S move, A / D move sideways and Q / E turn, the arrows and Delete / Page Down staying as second keys. The three
        /// actions those letters had go to free keys.
        /// </summary>
        public static KeyScheme Wasd { get; } = new KeyScheme(new Dictionary<string, string[]>
        {
            ["Camera/Forward"] = new[] { "w", "upArrow" },
            ["Camera/Back"] = new[] { "s", "downArrow" },
            ["Camera/StrafeLeft"] = new[] { "a", "delete" },
            ["Camera/StrafeRight"] = new[] { "d", "pageDown" },
            ["Camera/TurnLeft"] = new[] { "q", "leftArrow" },
            ["Camera/TurnRight"] = new[] { "e", "rightArrow" },
            ["Selection/Scatter"] = new[] { "t" },
            ["Session/LevelStatus"] = new[] { "o" },
            ["Spectator/Director"] = new[] { "k" },
        });

        /// <summary>The actions whose keys it changes.</summary>
        public IReadOnlyCollection<string> Actions => _keys.Keys;

        /// <summary>The key of <paramref name="action"/>'s <paramref name="slot"/> (empty when none).</summary>
        public KeyChord Get(string action, int slot) =>
            _keys.TryGetValue(action, out string[] keys) && slot >= 0 && slot < keys.Length
                ? new KeyChord("<Keyboard>/" + keys[slot], ModifierKeys.None)
                : KeyChord.None;
    }
}
