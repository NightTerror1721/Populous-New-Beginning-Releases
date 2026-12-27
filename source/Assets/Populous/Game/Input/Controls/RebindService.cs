using System;
using UnityEngine.InputSystem;

namespace Populous.Input.Controls
{
    /// <summary>
    /// Key rebinding for the options' controls tab (plan F13.9, key map K-plan PR C): <see cref="Start"/> listens for the next
    /// key of the keyboard, or the middle or a side button of the mouse (<see cref="MouseButtons"/>), and the modifiers held with
    /// it (a plain-only action drops them); Esc cancels and a right click clears the slot; a key with all three modifiers is
    /// refused. What was pressed goes to the caller, which checks clashes and writes it into <see cref="Keys"/>.
    /// Escape, the console key (`), the Windows / menu keys and the modifiers alone are never taken.
    /// </summary>
    public sealed class RebindService : IDisposable
    {
        private const string ClearPath = "<Mouse>/rightButton";

        private static readonly string[] Refused =
        {
            "<Keyboard>/escape", "<Keyboard>/backquote", "<Keyboard>/anyKey", "<Keyboard>/leftMeta", "<Keyboard>/rightMeta",
            "<Keyboard>/contextMenu", "<Keyboard>/printScreen", "<Keyboard>/leftShift", "<Keyboard>/rightShift",
            "<Keyboard>/leftCtrl", "<Keyboard>/rightCtrl", "<Keyboard>/leftAlt", "<Keyboard>/rightAlt", "<Keyboard>/shift",
            "<Keyboard>/ctrl", "<Keyboard>/alt", "<Keyboard>/capsLock", "<Keyboard>/numLock",
        };

        private readonly InputAction _listener;
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private string _captured;

        /// <summary>A service over <paramref name="keys"/>.</summary>
        public RebindService(KeyBindings keys)
        {
            Keys = keys ?? throw new ArgumentNullException(nameof(keys));
            _listener = new InputAction("Rebind", InputActionType.Button, "<Keyboard>/anyKey");
        }

        /// <summary>The keys being edited.</summary>
        public KeyBindings Keys { get; }

        /// <summary>The actions.</summary>
        public InputActionAsset Asset => Keys.Asset;

        /// <summary>True while it waits for a key.</summary>
        public bool IsRebinding => _operation != null;

        /// <summary>The slot being rebound (its action null when none).</summary>
        public KeySlot Pending { get; private set; }

        /// <summary>Every key of <paramref name="actionPath"/>, rebindable or not ("—" when it has none or is unknown).</summary>
        public string DisplayOf(string actionPath)
        {
            string keys = Keys.DisplayOf(actionPath);
            if (keys != null)
            {
                return keys;
            }

            InputAction action = string.IsNullOrEmpty(actionPath) ? null : Asset.FindAction(actionPath, false);
            string text = action?.GetBindingDisplayString();
            return string.IsNullOrEmpty(text) ? "—" : text;
        }

        /// <summary>
        /// Listens for a key for <paramref name="slot"/> of <paramref name="actionPath"/>. <paramref name="done"/> gets the
        /// chord pressed (empty after a right click: clear the slot) or null when cancelled.
        /// </summary>
        public bool Start(string actionPath, int slot, Action<KeyChord?> done)
        {
            if (_operation != null || !Keys.Contains(actionPath) || slot < 0 || slot >= KeyBindings.Slots)
            {
                return false;
            }

            Pending = new KeySlot(actionPath, slot);
            _captured = null;
            bool plainOnly = Keys.IsPlainOnly(actionPath);
            _operation = _listener.PerformInteractiveRebinding(0)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath(ClearPath)
                .WithControlsHavingToMatchPath(MouseButtons.Middle)
                .WithControlsHavingToMatchPath(MouseButtons.Back)
                .WithControlsHavingToMatchPath(MouseButtons.Forward)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnApplyBinding((op, path) => _captured = path)
                .OnComplete(op => Finish(done, Chord(_captured, plainOnly)))
                .OnCancel(op => Finish(done, null));
            foreach (string refused in Refused)
            {
                _operation.WithControlsExcluding(refused);
            }

            _operation.Start();
            return true;
        }

        /// <summary>Stops listening.</summary>
        public void Cancel() => _operation?.Cancel();

        /// <inheritdoc/>
        public void Dispose()
        {
            _operation?.Cancel();
            _operation?.Dispose();
            _operation = null;
            _listener.Dispose();
        }

        // The chord for a pressed path: the modifiers held now (none for a plain-only action), empty for the clear click.
        private static KeyChord? Chord(string path, bool plainOnly)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (string.Equals(path, ClearPath, StringComparison.OrdinalIgnoreCase))
            {
                return KeyChord.None;
            }

            var mods = ModifierKeys.None;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !plainOnly)
            {
                if (keyboard.shiftKey.isPressed)
                {
                    mods |= ModifierKeys.Shift;
                }

                if (keyboard.ctrlKey.isPressed)
                {
                    mods |= ModifierKeys.Ctrl;
                }

                if (keyboard.altKey.isPressed)
                {
                    mods |= ModifierKeys.Alt;
                }
            }

            // Three modifiers do not fit a composite: refused (the slot stays as it was) rather than silently cut down.
            return mods == (ModifierKeys.Shift | ModifierKeys.Ctrl | ModifierKeys.Alt) ? null : new KeyChord(path, mods);
        }

        private void Finish(Action<KeyChord?> done, KeyChord? chord)
        {
            _operation?.Dispose();
            _operation = null;
            Pending = default;
            done?.Invoke(chord);
        }
    }
}
