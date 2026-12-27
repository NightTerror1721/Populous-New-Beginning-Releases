using System;
using System.Collections.Generic;
using Populous.Input.Controls;
using Populous.UI.Menus;
using Populous.UI.Text;

namespace Populous.App.Settings
{
    /// <summary>
    /// The options' key binds (key map K-plan PR C). Texts <c>key.&lt;Map&gt;/&lt;Action&gt;#&lt;slot&gt;</c> show a slot
    /// ("…" while it listens) and <c>key.&lt;Map&gt;/&lt;Action&gt;</c> all of the action's keys. A rebind that clashes with
    /// another action opens <see cref="ConflictScreen"/>: swap the keys, take the key from the other, keep both or cancel.
    /// Every change is written into the settings through <c>save</c> (<see cref="KeyBindings.Save"/>'s form).
    /// </summary>
    public sealed class KeyBindingsBinder
    {
        /// <summary>The clash dialog.</summary>
        public const string ConflictScreen = "keyConflict";

        private readonly RebindService _rebind;
        private readonly Action<string> _save;
        private readonly List<KeySlot> _conflicts = new List<KeySlot>();
        private ITextSource _text;
        private KeySlot _pending;
        private KeyChord _pendingChord;

        /// <summary>A binder over <paramref name="rebind"/>; <paramref name="save"/> stores the saved form in the settings.</summary>
        public KeyBindingsBinder(RebindService rebind, Action<string> save)
        {
            _rebind = rebind ?? throw new ArgumentNullException(nameof(rebind));
            _save = save ?? throw new ArgumentNullException(nameof(save));
        }

        /// <summary>Opens a menu screen by id (the clash dialog); null: clashes are kept without asking.</summary>
        public Func<string, bool> OpenScreen { get; set; }

        /// <summary>The keys.</summary>
        public KeyBindings Keys => _rebind.Keys;

        /// <summary>Registers the texts and actions.</summary>
        public void Register(SettingBinding binding, ActionRegistry actions, ITextSource text)
        {
            _text = text;
            foreach (string path in Keys.Actions)
            {
                string action = path;
                binding.RegisterText("key." + action, () => _rebind.DisplayOf(action));
                for (int slot = 0; slot < KeyBindings.Slots; slot++)
                {
                    int s = slot;
                    binding.RegisterText("key." + action + "#" + s,
                        () => SlotText(action, s));
                }
            }

            binding.RegisterText("keyConflict.text", ConflictText);
            actions.Register("keys.swap", (c, arg) => Resolve(c, ConflictChoice.Swap));
            actions.Register("keys.replace", (c, arg) => Resolve(c, ConflictChoice.Replace));
            actions.Register("keys.keepBoth", (c, arg) => Resolve(c, ConflictChoice.KeepBoth));
            actions.Register("options.resetKeys", (c, arg) =>
            {
                Keys.ResetAll();
                _save(string.Empty);
            });
            actions.Register("keys.wasd", (c, arg) =>
            {
                Keys.Use(KeyScheme.Wasd);
                _save(Keys.Save());
            });
        }

        /// <summary>
        /// Starts rebinding the slot of key-bind path <paramref name="bind"/>: <c>key.Map/Action#1</c> (no <c>#</c>: slot 0).
        /// </summary>
        public void Rebind(string bind)
        {
            if (!TryParse(bind, out string action, out int slot))
            {
                return;
            }

            _pending = default; // a clash dialog closed with Cancel left its question behind
            _conflicts.Clear();
            _rebind.Start(action, slot, chord => Recorded(action, slot, chord));
        }

        /// <summary>Loads the saved form; false (defaults kept) when it does not read.</summary>
        public bool Load(string saved) => Keys.Load(saved);

        /// <summary>Reads <c>key.Map/Action#slot</c>.</summary>
        public static bool TryParse(string bind, out string action, out int slot)
        {
            action = null;
            slot = 0;
            if (bind == null || !bind.StartsWith("key.", StringComparison.Ordinal))
            {
                return false;
            }

            string rest = bind.Substring(4);
            int hash = rest.IndexOf('#');
            if (hash >= 0)
            {
                if (hash != rest.Length - 2 || rest[hash + 1] < '0' || rest[hash + 1] >= '0' + KeyBindings.Slots)
                {
                    return false;
                }

                slot = rest[hash + 1] - '0';
                rest = rest.Substring(0, hash);
            }

            action = rest;
            return action.Length > 0;
        }

        /// <summary>What a key pressed for a slot does: clears it (empty chord), sets it, or asks about a clash.</summary>
        public void Recorded(string action, int slot, KeyChord? chord)
        {
            if (!chord.HasValue)
            {
                return; // cancelled
            }

            KeyChord c = chord.Value;
            if (c.IsEmpty || Keys.ConflictsOf(action, c, _conflicts) == 0 || OpenScreen == null || OnlyDefaultClashes(action, c))
            {
                Keys.Set(action, slot, c);
                _save(Keys.Save());
                return;
            }

            _pending = new KeySlot(action, slot);
            _pendingChord = Keys.IsPlainOnly(action) ? c.Plain : c;
            if (!OpenScreen(ConflictScreen))
            {
                Resolve(default, ConflictChoice.KeepBoth);
            }
        }

        /// <summary>Settles the clash the dialog asked about.</summary>
        public void Resolve(ConflictChoice choice)
        {
            if (_pending.Action == null)
            {
                return;
            }

            KeyChord previous = Keys.Get(_pending.Action, _pending.Slot);
            Keys.Set(_pending.Action, _pending.Slot, _pendingChord);
            if (choice != ConflictChoice.KeepBoth)
            {
                for (int i = 0; i < _conflicts.Count; i++)
                {
                    // A swap hands the old key to one action only (the first): the others lose the key, as with Replace.
                    KeyChord given = choice == ConflictChoice.Swap && i == 0 ? previous : KeyChord.None;
                    Keys.Set(_conflicts[i].Action, _conflicts[i].Slot, given);
                }
            }

            _pending = default;
            _conflicts.Clear();
            _save(Keys.Save());
        }

        // The default keys share some keys on purpose (Space: skip and turn plan; = and Shift+=): putting an action's own
        // default key back, while every action it meets still has its defaults, asks nothing.
        private bool OnlyDefaultClashes(string action, KeyChord chord)
        {
            bool own = chord == Keys.DefaultOf(action, 0) || chord == Keys.DefaultOf(action, 1);
            if (!own)
            {
                return false;
            }

            foreach (KeySlot other in _conflicts)
            {
                if (Keys.Get(other.Action, other.Slot) != Keys.DefaultOf(other.Action, other.Slot))
                {
                    return false;
                }
            }

            return true;
        }

        // A slot's text: "…" while it listens for a key.
        private string SlotText(string action, int slot)
        {
            bool listening = _rebind.IsRebinding && _rebind.Pending.Equals(new KeySlot(action, slot));
            if (listening)
            {
                return "…";
            }

            return Keys.DisplayOf(action, slot);
        }

        private void Resolve(MenuContext c, ConflictChoice choice)
        {
            Resolve(choice);
            c.Stack?.Close(ConflictScreen);
        }

        private string ConflictText()
        {
            if (_pending.Action == null || _text == null)
            {
                return string.Empty;
            }

            string others = null;
            foreach (KeySlot other in _conflicts)
            {
                string name = _text.Get(TextKey.Ui(KeyBindingCatalog.LabelOf(other.Action)));
                others = others == null ? name : others + ", " + name;
            }

            string format = _text.Get(TextKey.Ui("ui.keys.conflict"));
            return format.Replace("{key}", KeyBindings.Display(_pendingChord)).Replace("{actions}", others ?? string.Empty);
        }
    }
}
