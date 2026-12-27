using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A key binding: the action's two key slots side by side (texts <c>&lt;bind&gt;#0</c> and <c>#1</c>); a press on a slot
    /// or Enter on the focused one (Left / Right pick it) starts rebinding it.
    /// </summary>
    public sealed class KeyBindView : FormRowView
    {
        private const int Slots = 2;

        private readonly string[] _slotBinds = new string[Slots];
        private string _bindFor;
        private TextMeshProUGUI _second;
        private int _slot;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.KeyBind;

        /// <summary>The slot Enter rebinds.</summary>
        public int FocusedSlot => _slot;

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (Enabled)
            {
                _slot = SlotAt(at);
                Env.Rebind?.Invoke(SlotBind(_slot));
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (!Enabled)
            {
                return false;
            }

            switch (key)
            {
                case MenuKey.Accept:
                    Env.Rebind?.Invoke(SlotBind(_slot));
                    return true;
                case MenuKey.Left when _slot > 0:
                    _slot--;
                    return true;
                case MenuKey.Right when _slot < Slots - 1:
                    _slot++;
                    return true;
                default:
                    return false;
            }
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            TextPool.Place(Value, Cell(0));
            TextPool.Place(_second, Cell(1));
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            base.Draw(g, focused);
            for (int i = 0; i < Slots; i++)
            {
                Rect r = Cell(i);
                r = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
                bool lit = focused && Enabled && i == _slot;
                ScrollViewWidget.Outline(g, r, lit ? new Color32(0xf0, 0xc3, 0x5a, 255) : ScrollViewWidget.PaneLine, lit ? 2f : 1f);
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            base.Refresh(focused);
            Env.Look.Style(_second, MenuTextRole.Plain, MenuLook.SmallSize + 2f);
            _second.alpha = Value.alpha;
            _second.overflowMode = TextOverflowModes.Ellipsis;
            Value.overflowMode = TextOverflowModes.Ellipsis;
            SetText(_second, Env.Binding.GetText(SlotBind(1)) ?? "—");
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            base.Detach();
            Free(ref _second);
        }

        /// <inheritdoc/>
        protected override string ValueText() => Env.Binding.GetText(SlotBind(0)) ?? Env.Binding.GetText(Def.Bind) ?? "—";

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            base.OnAttach(parent);
            _second = Label(parent, MenuTextRole.Plain, MenuLook.SmallSize);
            _second.alignment = TextAlignmentOptions.Center;
        }

        // The text path of a slot, built once per bind.
        private string SlotBind(int slot)
        {
            if (!ReferenceEquals(_bindFor, Def.Bind))
            {
                _bindFor = Def.Bind;
                for (int i = 0; i < Slots; i++)
                {
                    _slotBinds[i] = Def.Bind + "#" + i;
                }
            }

            return _slotBinds[slot];
        }

        private int SlotAt(Vector2 at) => at.x >= ControlRect.center.x ? 1 : 0;

        private Rect Cell(int slot)
        {
            Rect c = ControlRect;
            float w = c.width / Slots;
            return new Rect(c.x + (slot * w), c.y, w, c.height);
        }
    }
}
