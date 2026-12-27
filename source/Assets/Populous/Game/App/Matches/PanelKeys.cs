using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.UI.Buildings;
using Populous.UI.Hud.Panel;
using Populous.UI.Slots;
using Populous.UI.Slots.Sources;
using Populous.UI.Spells;
using UnityEngine.InputSystem;

namespace Populous.App.Matches
{
    /// <summary>
    /// The 1.5's key actions with no default key (key map PR D3; 0xE3 … 0x108, names lang 1661 … 1698), as presses of the
    /// side panel: each spell (its definition id in PascalCase, <c>Panel/InsectPlague</c>), each building to place
    /// (<c>Panel/Hut</c>, <c>Panel/WarriorTraining</c> …), <c>SelectShaman</c>, <c>SelectAll</c> and <c>Select</c> + a person
    /// type in the plural (<c>SelectBraves</c>, <c>SelectSpies</c>: all of them, as Shift + click on the type) and
    /// <c>DeselectAll</c>. An action matches the match's definitions by name, so a mod's spell or building only needs an action
    /// named after it. No allocation per frame.
    /// </summary>
    public sealed class PanelKeys
    {
        /// <summary>The map of these actions.</summary>
        public const string MapName = "Panel";

        /// <summary>The action that clears the selection (1.5 DESELECT MULTIPLE).</summary>
        public const string DeselectAll = "DeselectAll";

        private readonly InputActionMap _map;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly SpellPipKind[] _pips = new SpellPipKind[SlotModel.MaxPips];

        /// <summary>Keys over <paramref name="map"/> (the <c>Panel</c> map of the controls), or none when null.</summary>
        public PanelKeys(InputActionMap map) => _map = map;

        /// <summary>How many actions found their panel button in the bound match.</summary>
        public int Count => _entries.Count;

        /// <summary>Matches the actions with <paramref name="world"/>'s spells, buildings and person types (a new match).</summary>
        public void Bind(IWorldView world)
        {
            _entries.Clear();
            if (_map == null || world == null)
            {
                return;
            }

            GameDefinitions d = world.Definitions.Source;
            foreach (InputAction action in _map.actions)
            {
                if (TryResolve(d, action.name, out string source, out int item, out SlotAction press))
                {
                    string building = source == BuildingSlotSource.SourceKind ? d.Buildings[item].Id : null;
                    _entries.Add(new Entry(action, source, item, press, building));
                }
            }
        }

        /// <summary>
        /// Presses the buttons whose keys went down this frame on <paramref name="actions"/>; <paramref name="deselect"/> runs
        /// for <see cref="DeselectAll"/>. As on the panel, a spell or building button that is off for <paramref name="tribe"/>
        /// takes no press and makes no sound.
        /// </summary>
        public void Read(IWorldView world, TribeId tribe, ISlotActions actions, Action deselect)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (!e.Action.WasPressedThisFrame())
                {
                    continue;
                }

                if (e.Source == null)
                {
                    deselect?.Invoke();
                }
                else if (!IsOn(world, tribe, in e))
                {
                    continue;
                }
                else
                {
                    actions?.Press(e.Source, e.Item, e.Press);
                }
            }
        }

        /// <summary>
        /// The panel button of action <paramref name="name"/>: false when it names nothing of <paramref name="d"/>. A null
        /// <paramref name="source"/> is <see cref="DeselectAll"/>.
        /// </summary>
        public static bool TryResolve(GameDefinitions d, string name, out string source, out int item, out SlotAction press)
        {
            source = null;
            item = 0;
            press = SlotAction.Primary;
            if (string.IsNullOrEmpty(name) || d == null)
            {
                return false;
            }

            switch (name)
            {
                case DeselectAll:
                    return true;
                case "SelectShaman":
                    source = SidePanelPresenter.ShamanSource;
                    return true;
                case "SelectAll":
                    source = SidePanelPresenter.TotalSource;
                    press = SlotAction.Primary | SlotAction.Shift;
                    return true;
            }

            for (int i = 0; i < d.Spells.Count; i++)
            {
                if (name == Pascal(d.Spells[i].Id))
                {
                    source = SpellSlotSource.SourceKind;
                    item = i;
                    return true;
                }
            }

            for (int i = 0; i < d.Buildings.Count; i++)
            {
                if (name == Pascal(d.Buildings[i].Id))
                {
                    source = BuildingSlotSource.SourceKind;
                    item = i;
                    return true;
                }
            }

            for (int i = 0; i < d.Units.Count; i++)
            {
                if (name == "Select" + Plural(Pascal(d.Units[i].Id)))
                {
                    source = SidePanelPresenter.TypeSource;
                    item = i;
                    press = SlotAction.Primary | SlotAction.Shift; // "select all braves": Shift + click on the type
                    return true;
                }
            }

            return false;
        }

        // The same test as the panel's spell and building buttons (SpellSlotSource / BuildingSlotSource.Press).
        private bool IsOn(IWorldView world, TribeId tribe, in Entry e)
        {
            if (e.Source == SpellSlotSource.SourceKind)
            {
                return world != null && SpellButtonLook.Of(world, tribe, e.Item, false, false, _pips).Enabled;
            }

            if (e.Source == BuildingSlotSource.SourceKind)
            {
                return world != null && BuildingBarOrder.StateOf(world, tribe, e.Building) == BuildingButtonState.Available;
            }

            return true;
        }

        /// <summary><c>insect-plague</c> → <c>InsectPlague</c>.</summary>
        public static string Pascal(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return string.Empty;
            }

            var b = new System.Text.StringBuilder(id.Length);
            bool upper = true;
            foreach (char c in id)
            {
                if (c == '-' || c == '_')
                {
                    upper = true;
                    continue;
                }

                b.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }

            return b.ToString();
        }

        private static string Plural(string word)
        {
            if (word.EndsWith("y", StringComparison.Ordinal))
            {
                return word.Substring(0, word.Length - 1) + "ies";
            }

            return word + "s";
        }

        private readonly struct Entry
        {
            public Entry(InputAction action, string source, int item, SlotAction press, string building)
            {
                Action = action;
                Source = source;
                Item = item;
                Press = press;
                Building = building;
            }

            public string Building { get; }

            public InputAction Action { get; }

            public string Source { get; }

            public int Item { get; }

            public SlotAction Press { get; }
        }
    }
}
