using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.UI.Buildings;
using Populous.UI.Hud;
using Populous.UI.Text;
using Populous.UI.Theme;

namespace Populous.UI.Slots.Sources
{
    /// <summary>
    /// The buildings page (slots): each slot holds the buildings <c>hud.json</c> gives it (<see cref="SlotArrangement"/>; a
    /// shared slot rotates with the middle button); buildings with no slot (a mod's) fill the first free one in
    /// <see cref="BuildingBarOrder.Candidates"/> order. States from <see cref="BuildingBarOrder.StateOf"/>. Key = slot index;
    /// press item = the building's definition index or <see cref="BuildingBarOrder.GuardPostItem"/>.
    /// </summary>
    public sealed class BuildingSlotSource : ISlotSource, ISlotArrangeable
    {
        /// <summary>The kind in <c>hud.json</c>.</summary>
        public const string SourceKind = "buildings";

        private readonly SlotArrangement _slots = new SlotArrangement();
        private IReadOnlyList<IReadOnlyList<string>> _layout = Array.Empty<IReadOnlyList<string>>();
        private List<string> _ids = new List<string>();
        private string[][] _icons = Array.Empty<string[]>();
        private TextKey[] _tooltips = Array.Empty<TextKey>();
        private int[] _picked = Array.Empty<int>();
        private int[] _shown = Array.Empty<int>();
        private object _definitions;
        private bool _bound;

        /// <inheritdoc/>
        public string Kind => SourceKind;

        /// <inheritdoc/>
        public HudDataKind Stamp => HudDataKind.Buildings;

        /// <summary>Layout warnings of the last arrangement (ids in two slots).</summary>
        public IReadOnlyList<string> Warnings => _slots.Warnings;

        /// <inheritdoc/>
        public void BindSlots(IReadOnlyList<IReadOnlyList<string>> slots)
        {
            _layout = slots ?? Array.Empty<IReadOnlyList<string>>();
            _bound = false;
        }

        /// <summary>The slot of building <paramref name="id"/>, or −1 (after a fill or capacity call).</summary>
        public int SlotOf(string id)
        {
            int c = _ids.IndexOf(id);
            return c >= 0 ? _slots.SlotOf(c) : -1;
        }

        /// <summary>The building id shown in slot <paramref name="key"/> (after a fill), or null.</summary>
        public string IdOf(int key) => (uint)key < (uint)_shown.Length && _shown[key] >= 0 ? _ids[_shown[key]] : null;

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
                var level = new Level(world, tribe, _ids);
                int c = _slots.Show(i, _picked[i], ref level, out int active, out int activeIndex);
                _shown[i] = c;
                BuildingButtonState state = c >= 0 ? BuildingBarOrder.StateOf(world, tribe, _ids[c]) : BuildingButtonState.None;
                bool on = state == BuildingButtonState.Available;
                bool held = on && i == pointer.Held;
                ref SlotModel slot = ref slots[i];
                slot = default;
                slot.Key = i;
                slot.Count = -1;
                slot.AltCount = (byte)Math.Max(1, Math.Min(active, byte.MaxValue)); // the badge: only 2+ available buildings
                slot.AltIndex = (byte)activeIndex;
                slot.State = on ? SlotState.On : state == BuildingButtonState.Discoverable ? SlotState.Discoverable : SlotState.Off;
                slot.Frame = held ? SlotFrame.Pressed : i == pointer.Hovered ? SlotFrame.Hover : SlotFrame.Normal;
                slot.Icon = state == BuildingButtonState.None ? null : _icons[c][held ? 2 : on ? 0 : 1];
                slot.Question = state == BuildingButtonState.Discoverable;
                slot.QuestionIcon = HudPieces.BuildingQuestion;
                slot.Faded = !on;
                slot.Tooltip = on ? _tooltips[c] : state == BuildingButtonState.Discoverable ? PanelTooltipTexts.BuildingUnavailable : default;
            }
        }

        /// <inheritdoc/>
        public string FramePrefix(in SlotModel slot) =>
            slot.Frame == SlotFrame.Pressed ? HudPieces.SlotFrameHeld : slot.Frame == SlotFrame.Hover ? HudPieces.SlotFrameHover : HudPieces.SlotFrame;

        /// <inheritdoc/>
        public void Press(HudContext context, int key, SlotAction action, ISlotActions actions)
        {
            if ((action & SlotAction.Middle) != 0)
            {
                Rotate(context, key);
                return;
            }

            string id = IdOf(key);
            if (id != null && context?.World != null
                && BuildingBarOrder.StateOf(context.World.View, context.World.LocalTribe, id) == BuildingButtonState.Available)
            {
                actions?.Press(SourceKind, BuildingBarOrder.ItemOf(context.World.View, id), action);
            }
        }

        /// <summary>Shows the next available building of shared slot <paramref name="key"/> (middle click); false with fewer than two.</summary>
        public bool Rotate(HudContext context, int key)
        {
            IWorldView world = context?.World?.View;
            if (world == null || (uint)key >= (uint)_slots.SlotCount)
            {
                return false;
            }

            var level = new Level(world, context.World.LocalTribe, _ids);
            int next = _slots.NextActive(key, _shown[key], ref level);
            if (next < 0)
            {
                return false;
            }

            _picked[key] = next;
            return true;
        }

        /// <summary>Atlas name of a building icon (as <c>SpellUiSprites.BuildingIconName</c>).</summary>
        public static string IconName(string id, string state) => "building-icon-" + id + "-" + state;

        // 2 = available, 1 = "?" (a discovery gives it), 0 = none.
        private readonly struct Level : ISlotMemberLevel
        {
            private readonly IWorldView _world;
            private readonly TribeId _tribe;
            private readonly List<string> _ids;

            public Level(IWorldView world, TribeId tribe, List<string> ids)
            {
                _world = world;
                _tribe = tribe;
                _ids = ids;
            }

            public int LevelOf(int candidate)
            {
                BuildingButtonState state = BuildingBarOrder.StateOf(_world, _tribe, _ids[candidate]);
                return state == BuildingButtonState.Available ? 2 : state == BuildingButtonState.Discoverable ? 1 : 0;
            }
        }

        // The candidates, names and slots, when the definitions change (a new match).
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
            _ids = world != null ? BuildingBarOrder.Candidates(world.Definitions.Source.Buildings) : new List<string>();
            _icons = new string[_ids.Count][];
            _tooltips = new TextKey[_ids.Count];
            for (int i = 0; i < _ids.Count; i++)
            {
                string id = _ids[i];
                _icons[i] = new[] { IconName(id, "available"), IconName(id, "unavailable"), IconName(id, "clicked") };
                _tooltips[i] = PanelTooltipTexts.Building(id);
            }

            _slots.Arrange(_layout, _ids);
            _picked = new int[_slots.SlotCount];
            _shown = new int[_slots.SlotCount];
            Array.Fill(_picked, -1);
            Array.Fill(_shown, -1);
        }
    }
}
