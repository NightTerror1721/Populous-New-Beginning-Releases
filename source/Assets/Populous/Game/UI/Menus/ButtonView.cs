using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>A button: its label or bound text (hi when focused), or a framed button in dialogs.</summary>
    public sealed class ButtonView : WidgetView
    {
        private TextMeshProUGUI _label;
        private bool _held;
        private bool _away;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Button;

        /// <inheritdoc/>
        public override float Measure(float width) => Env.Dark ? 34f : Env.FramedButtons ? 22f : 28f;

        /// <summary>The label's preferred width (dialog rows).</summary>
        public float PreferredWidth => _label != null ? _label.GetPreferredValues(_label.text).x : 0f;

        /// <inheritdoc/>
        public override void Detach()
        {
            Free(ref _label);
            _held = false;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            TextPool.Place(_label, rect);
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            if (Env.FramedButtons)
            {
                string frame = _held ? "button-frame-held" : focused ? "button-frame-hover" : "button-frame";
                g.Nine(frame, Rect, new Color32(255, 255, 255, 255));
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            if (Env.FramedButtons)
            {
                Env.Look.Style(_label, MenuTextRole.Ink, MenuLook.InkSize); // the slab's ink: gold ramp + shadow, as the 1.5's box text
            }
            else
            {
                Env.Look.Style(_label, RoleOf(focused), MenuLook.ItemSize);
            }

            SetText(_label, Def.Bind != null && Env.Binding.Has(Def.Bind) ? Env.Binding.GetText(Def.Bind) : TextOf(Def.Label));
            if (!Env.FramedButtons && !Env.Dark)
            {
                TextPool.FitWidth(_label, 0.7f); // a menu's line (a columns screen and a dialog make the button as wide as its label)
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            _held = Enabled;
            _away = false;
            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at) => _away = !Rect.Contains(at);

        /// <inheritdoc/>
        public override void Release()
        {
            if (_held)
            {
                _held = false;
                if (!_away)
                {
                    Activate(); // released off the button: nothing
                }
            }
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (key != MenuKey.Accept || !Enabled)
            {
                return false;
            }

            Activate();
            return true;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _label = Label(parent, MenuTextRole.Normal, MenuLook.ItemSize);
            _label.alignment = TextAlignmentOptions.Center;
        }

        private void Activate()
        {
            if (Def.Action != null)
            {
                Env.Run(Substitute != null ? Substitute(Def.Action) : Def.Action, Def.Confirm);
            }
        }
    }
}
