using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>A setting control: its label on the left half, its value on the right (toggles, selectors, dropdowns, key binds).</summary>
    public abstract class FormRowView : WidgetView
    {
        /// <summary>A labelled row on a dark (columns) screen: taller, as the screen is laid out at 1080 lines, not 480.</summary>
        public const float DarkRowHeight = 34f;

        // Space between a dark field's edge and its text, px.
        private const float FieldInset = 6f;

        /// <inheritdoc/>
        public override float Measure(float width) => Env != null && Env.Dark && !string.IsNullOrEmpty(Def.Label) ? DarkRowHeight : base.Measure(width);

        private TextMeshProUGUI _label;

        /// <summary>The value label.</summary>
        protected TextMeshProUGUI Value { get; private set; }

        /// <summary>Where the control is.</summary>
        protected Rect ControlRect => string.IsNullOrEmpty(Def?.Label)
            ? Rect // no label (a table cell): the control takes the row
            : new Rect(Rect.x + (Rect.width * Split), Rect.y, Rect.width * (1f - Split), Rect.height);

        // The label's share of the row: half, 40 % on a dark (columns) screen, whose values are longer than its labels.
        private float Split => Env != null && Env.Dark ? 0.4f : 0.5f;

        /// <summary>A field's box on a dark screen (columns screens), over which the value reads.</summary>
        protected void DrawField(MenuGraphic g, bool focused, bool outlineOnLight = false)
        {
            Rect r = ControlRect;
            r = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
            if (!Env.Dark)
            {
                // A text field in a menu box (renaming a save) keeps its edge, or an empty one cannot be seen.
                if (outlineOnLight)
                {
                    ScrollViewWidget.Outline(g, r, focused && Enabled ? new Color32(0xf0, 0xc3, 0x5a, 255) : ScrollViewWidget.PaneLine, 1f);
                }

                return;
            }

            g.Fill(r, Enabled ? new Color32(0x1d, 0x13, 0x0a, 235) : new Color32(0x1d, 0x13, 0x0a, 120));
            ScrollViewWidget.Outline(g, r, focused && Enabled ? new Color32(0xf0, 0xc3, 0x5a, 255) : ScrollViewWidget.PaneLine, 1f);
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            Free(ref _label);
            TextMeshProUGUI v = Value;
            Free(ref v);
            Value = null;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            float inset = Env != null && Env.Dark ? FieldInset : 0f; // the text stays off a dark field's edges
            TextPool.Place(_label, new Rect(rect.x + inset, rect.y, (rect.width * Split) - 6f - inset, rect.height));
            Rect value = ControlRect;
            TextPool.Place(Value, new Rect(value.x + inset, value.y, value.width - (2f * inset), value.height));
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            Env.Look.Style(_label, RoleOf(focused), MenuLook.SmallSize + 2f);
            bool cell = string.IsNullOrEmpty(Def.Label);
            Env.Look.Style(Value, MenuTextRole.Plain, MenuLook.SmallSize + (cell ? 1f : 2f));
            Value.alpha = Enabled ? 1f : 0.4f;
            Value.overflowMode = Env.Dark ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            _label.overflowMode = Value.overflowMode;
            if (Env.Dark)
            {
                TextPool.Fit(_label, 0.7f); // long labels and values shrink before they cut (ES, DE…)
                TextPool.Fit(Value, cell ? 0.55f : 0.7f); // a table's cells are narrow
            }

            SetText(_label, TextOf(Def.Label));
            SetText(Value, ValueText());
            if (!Env.Dark)
            {
                TextPool.FitWidth(_label, 0.6f); // a long label would lose its start at the box's edge
                TextPool.FitWidth(Value, 0.6f);
            }
        }

        /// <summary>The value shown.</summary>
        protected abstract string ValueText();

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _label = Label(parent, MenuTextRole.Normal, MenuLook.SmallSize);
            _label.alignment = TextAlignmentOptions.MidlineRight;
            Value = Label(parent, MenuTextRole.Plain, MenuLook.SmallSize);
            Value.alignment = TextAlignmentOptions.Center;
        }
    }
}
