using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.UI.Hud;
using Populous.UI.Spells;
using Populous.UI.Text;
using Populous.UI.Theme;

namespace Populous.UI.Slots.Sources
{
    /// <summary>
    /// The spells page (slots): each slot holds the spells <c>hud.json</c> gives it (<see cref="SlotArrangement"/>; a shared
    /// slot rotates with the middle button), spells with no slot fill the first free one by mana cost (stable). A shared slot
    /// shows the spell the player rotated to, else the first of its spells the tribe can see (not state 0). Looks from
    /// <see cref="SpellButtonLook"/> (frames, "?", pips, charge bar). Key = slot index; item = spell definition index. Icon
    /// names are built once per definitions (no allocation per fill).
    /// </summary>
    public sealed class SpellSlotSource : ISlotSource, ISlotArrangeable
    {
        /// <summary>The kind in <c>hud.json</c>.</summary>
        public const string SourceKind = "spells";

        private const int MaxSpells = 64;
        private readonly int[] _order = new int[MaxSpells];
        private readonly string[] _ids = new string[MaxSpells];
        private readonly string[][] _icons = new string[MaxSpells][]; // per candidate (cost order)
        private readonly TextKey[] _tooltips = new TextKey[MaxSpells];
        private readonly SpellPipKind[] _pips = new SpellPipKind[SlotModel.MaxPips];
        private readonly SlotArrangement _slots = new SlotArrangement();
        private int[] _picked = Array.Empty<int>(); // per slot: candidate the player rotated to, −1 = automatic
        private int[] _shown = Array.Empty<int>(); // per slot: candidate shown by the last fill, −1 = a gap
        private IReadOnlyList<IReadOnlyList<string>> _layout = Array.Empty<IReadOnlyList<string>>();
        private object _definitions;
        private bool _bound;
        private int _count;

        /// <inheritdoc/>
        public string Kind => SourceKind;

        /// <inheritdoc/>
        public HudDataKind Stamp => HudDataKind.Spells;

        /// <summary>Layout warnings of the last arrangement (ids in two slots).</summary>
        public IReadOnlyList<string> Warnings => _slots.Warnings;

        /// <inheritdoc/>
        public void BindSlots(IReadOnlyList<IReadOnlyList<string>> slots)
        {
            _layout = slots ?? Array.Empty<IReadOnlyList<string>>();
            _bound = false;
        }

        /// <summary>The spell shown in slot <paramref name="key"/> (after a fill), or −1.</summary>
        public int SpellOf(int key) => (uint)key < (uint)_slots.SlotCount && _shown[key] >= 0 ? _order[_shown[key]] : -1;

        /// <summary>The slot of spell <paramref name="spell"/> (definition index), or −1 (after a fill or capacity call).</summary>
        public int SlotOf(int spell)
        {
            int c = CandidateOf(spell);
            return c >= 0 ? _slots.SlotOf(c) : -1;
        }

        /// <summary>Spells sharing slot <paramref name="key"/> (0 = a gap).</summary>
        public int SharedCount(int key) => _slots.CountOf(key);

        /// <summary>
        /// The discovery picture of spell <paramref name="spell"/> (in the original: the greyish icon the reward announcement
        /// flies), or null.
        /// </summary>
        public string IconOf(int spell)
        {
            int c = CandidateOf(spell);
            return c >= 0 ? _icons[c][3] : null;
        }

        /// <inheritdoc/>
        public int Capacity(HudContext context)
        {
            Bind(context);
            return _slots.SlotCount;
        }

        /// <inheritdoc/>
        public void Fill(HudContext context, SlotPointer pointer, Span<SlotModel> slots)
        {
            Bind(context);
            IWorldView world = context?.World?.View;
            TribeId tribe = context?.World != null ? context.World.LocalTribe : default;
            int n = Math.Min(_slots.SlotCount, slots.Length);
            for (int i = 0; i < n; i++)
            {
                ref SlotModel slot = ref slots[i];
                var level = new Level(world, tribe, _order);
                _shown[i] = _slots.Show(i, _picked[i], ref level, out int active, out int activeIndex);
                if (_shown[i] < 0)
                {
                    // A gap the layout keeps: the empty frame, as a spell the tribe cannot see.
                    slot = default;
                    slot.Key = i;
                    slot.State = SlotState.Off;
                    slot.Faded = true;
                    slot.Count = -1;
                    slot.AltCount = 1;
                    slot.QuestionIcon = HudPieces.Question;
                    continue;
                }

                int c = _shown[i];
                SpellButtonLook look = SpellButtonLook.Of(world, tribe, _order[c], i == pointer.Held, i == pointer.Hovered, _pips);
                slot.Key = i;
                slot.State = look.State == SpellButtonState.None ? SlotState.Off
                    : look.State == SpellButtonState.Discoverable ? SlotState.Discoverable : SlotState.On;
                slot.Frame = (SlotFrame)look.Frame;
                // An empty slot (the frame only) or a "?" spell (its icon under the small "?"): the frame ghosted over the page tile.
                slot.Faded = slot.State == SlotState.Off || slot.State == SlotState.Discoverable;
                slot.QuestionIcon = HudPieces.Question;
                slot.IconFaded = false;
                slot.IconRise = 0;
                slot.Icon = look.Icon == SpellIconKind.None ? null : _icons[c][(int)look.Icon];
                slot.Question = look.Question;
                slot.PipCount = (byte)look.Pips;
                slot.Infinite = false;
                slot.PipKinds = 0;
                for (int k = 0; k < look.Pips; k++)
                {
                    slot.SetPipKind(k, (int)_pips[k]);
                }

                slot.Count = -1;
                slot.Bar = look.Bar;
                slot.BarValue = look.Progress;
                slot.BarMax = look.Cost;
                slot.Sparkle = look.CanSparkle;
                slot.AltCount = (byte)Math.Max(1, Math.Min(active, byte.MaxValue)); // the badge: only 2+ active spells
                slot.AltIndex = (byte)activeIndex;
                slot.Tooltip = look.Tooltip == SpellTooltip.Spell ? _tooltips[c]
                    : look.Tooltip == SpellTooltip.NotAvailable ? PanelTooltipTexts.SpellUnavailable : default;
            }
        }

        /// <inheritdoc/>
        public string FramePrefix(in SlotModel slot)
        {
            switch (slot.Frame)
            {
                case SlotFrame.Pressed: return HudPieces.ButtonFrameHeld;
                case SlotFrame.Hover: return HudPieces.ButtonFrameHover;
                case SlotFrame.Unavailable: return HudPieces.ButtonFrameOff;
                case SlotFrame.UnavailablePressed: return HudPieces.ButtonFrameOffHeld;
                case SlotFrame.UnavailableHover: return HudPieces.ButtonFrameOffHover;
                default: return HudPieces.ButtonFrame;
            }
        }

        /// <inheritdoc/>
        public void Press(HudContext context, int key, SlotAction action, ISlotActions actions)
        {
            if ((action & SlotAction.Middle) != 0)
            {
                Rotate(context, key);
                return;
            }

            int spell = SpellOf(key);
            if (spell >= 0 && context?.World != null
                && SpellButtonLook.Of(context.World.View, context.World.LocalTribe, spell, false, false, _pips).Enabled)
            {
                actions?.Press(SourceKind, spell, action);
            }
        }

        /// <summary>
        /// Shows the next active spell of shared slot <paramref name="key"/> (middle click); false when fewer than two of its
        /// spells are active (owned or with charges) for the local tribe.
        /// </summary>
        public bool Rotate(HudContext context, int key)
        {
            IWorldView world = context?.World?.View;
            if (world == null || (uint)key >= (uint)_slots.SlotCount)
            {
                return false;
            }

            var level = new Level(world, context.World.LocalTribe, _order);
            int next = _slots.NextActive(key, _shown[key], ref level);
            if (next < 0)
            {
                return false;
            }

            _picked[key] = next;
            return true;
        }

        // 2 = owned or charged (the spell can be cast), 1 = "?" (a discovery gives it), 0 = none.
        private readonly struct Level : ISlotMemberLevel
        {
            private readonly IWorldView _world;
            private readonly TribeId _tribe;
            private readonly int[] _order;

            public Level(IWorldView world, TribeId tribe, int[] order)
            {
                _world = world;
                _tribe = tribe;
                _order = order;
            }

            public int LevelOf(int candidate)
            {
                SpellButtonState state = SpellButtonLook.StateOf(SpellButtonFacts.Read(_world, _tribe, _order[candidate], false, false));
                return state == SpellButtonState.Owned || state == SpellButtonState.Charged ? 2 : state == SpellButtonState.Discoverable ? 1 : 0;
            }
        }

        private int CandidateOf(int spell)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_order[i] == spell)
                {
                    return i;
                }
            }

            return -1;
        }

        // The order and names, when the definitions change (a new match).
        private void Bind(HudContext context)
        {
            IWorldView world = context?.World?.View;
            object definitions = world?.Definitions.Source;
            if (_bound && ReferenceEquals(definitions, _definitions))
            {
                return;
            }

            _bound = true;
            _definitions = definitions;
            _count = 0;
            if (world == null)
            {
                _slots.Arrange(_layout, Array.Empty<string>());
                _picked = Array.Empty<int>();
                _shown = Array.Empty<int>();
                return;
            }

            IReadOnlyList<SpellDefinition> spells = world.Definitions.Source.Spells;
            _count = SpellBarOrder.Fill(spells, _order);
            for (int i = 0; i < _count; i++)
            {
                SpellDefinition spell = spells[_order[i]];
                string icon = string.IsNullOrEmpty(spell.Icon) ? spell.Id : spell.Icon;
                _icons[i] = new[] { "icon-" + icon + "-available", "icon-" + icon + "-unavailable", "icon-" + icon + "-clicked", "icon-" + icon + "-discovery" };
                _tooltips[i] = PanelTooltipTexts.Spell(spell.Id);
                _ids[i] = spell.Id;
            }

            _slots.Arrange(_layout, new ArraySegment<string>(_ids, 0, _count));
            _picked = new int[_slots.SlotCount];
            _shown = new int[_slots.SlotCount];
            Array.Fill(_picked, -1);
            Array.Fill(_shown, -1);
        }
    }
}
