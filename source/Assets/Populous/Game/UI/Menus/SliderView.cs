using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>An integer between min and max by step: the original slider (track + knob), dragged or stepped with ◀ ▶.</summary>
    public sealed class SliderView : FormRowView
    {
        private bool _dragging;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Slider;

        private float ValueWidth => !Env.Dark ? 44f : string.IsNullOrEmpty(Def.Label) ? 26f : 70f; // a table cell: a short value

        private Rect Track => new Rect(ControlRect.x + 4f, ControlRect.center.y - 6f, ControlRect.width - ValueWidth - 8f, 12f);

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            TextPool.Place(Value, new Rect(Rect.xMax - ValueWidth, Rect.y, ValueWidth, Rect.height));
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            Rect track = Track;
            if (Env.Dark)
            {
                // A dark panel: a drawn groove, filled up to the value (the sprite track is a light bevel that does not show).
                var groove = new Rect(track.x, track.center.y - 3f, track.width, 6f);
                g.Fill(groove, new Color32(0x14, 0x0c, 0x04, 230));
                g.Fill(new Rect(groove.x, groove.y, groove.width * Fraction(), groove.height), Enabled ? new Color32(0xb9, 0x85, 0x2b, 255) : new Color32(0x5a, 0x4a, 0x30, 255));
                ScrollViewWidget.Outline(g, groove, ScrollViewWidget.PaneLine, 1f);
            }
            else
            {
                g.Nine("slider-track", track, new Color32(255, 255, 255, 255), 0.6f);
            }

            Vector2 knob = g.SizeOf("slider-knob") * (Env.Dark ? 0.9f : 0.6f);
            float t = Fraction();
            float x = track.x + (t * (track.width - knob.x));
            Color32 tint = Enabled ? new Color32(255, 255, 255, 255) : new Color32(160, 160, 160, 255);
            g.Sprite(focused || _dragging ? "slider-knob-lit" : "slider-knob", new Rect(x, track.center.y - (knob.y * 0.5f), knob.x, knob.y), tint);
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (!Enabled)
            {
                return true;
            }

            _dragging = true;
            Drag(at);
            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at)
        {
            if (!_dragging)
            {
                return;
            }

            Rect track = Track;
            float t = Mathf.Clamp01((at.x - track.x) / Mathf.Max(1f, track.width));
            Set(Def.Min + Mathf.RoundToInt(t * (Def.Max - Def.Min)));
        }

        /// <inheritdoc/>
        public override void Release() => _dragging = false;

        /// <inheritdoc/>
        public override void Detach()
        {
            base.Detach();
            _dragging = false;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (!Enabled || (key != MenuKey.Left && key != MenuKey.Right))
            {
                return false;
            }

            Set(Env.Binding.GetInt(Def.Bind) + (key == MenuKey.Left ? -Def.Step : Def.Step));
            return true;
        }

        /// <inheritdoc/>
        protected override string ValueText() => Env.Binding.GetInt(Def.Bind).ToString(System.Globalization.CultureInfo.InvariantCulture);

        private float Fraction() => Mathf.Clamp01((Env.Binding.GetInt(Def.Bind) - Def.Min) / (float)Mathf.Max(1, Def.Max - Def.Min));

        private void Set(int value)
        {
            int step = Mathf.Max(1, Def.Step);
            value = Def.Min + (Mathf.RoundToInt((value - Def.Min) / (float)step) * step);
            value = Mathf.Clamp(value, Def.Min, Def.Max);
            if (value != Env.Binding.GetInt(Def.Bind))
            {
                Env.Binding.SetInt(Def.Bind, value);
            }
        }
    }
}
