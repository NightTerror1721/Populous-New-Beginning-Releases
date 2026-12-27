using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A row of buttons over a choice binding, the chosen one lit (plan F17.3, the Load mock-up's "All / Skirmish /
    /// Campaign"): a press or Left / Right picks. An option's text is the key <c>&lt;id&gt;.&lt;value&gt;</c> when the
    /// texts have it, else the value.
    /// </summary>
    public sealed class ChipsView : WidgetView
    {
        /// <summary>Height, px.</summary>
        public const float Height = 34f;

        private const float Pad = 14f;
        private const float Space = 6f;

        private static readonly Color32 OnFill = new Color32(0x9a, 0x6b, 0x1f, 245);
        private static readonly Color32 OffFill = new Color32(0x3a, 0x26, 0x10, 235);

        private readonly List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();
        private readonly List<Rect> _rects = new List<Rect>();
        private readonly List<string> _options = new List<string>();
        private RectTransform _parent;
        private int _hover = -1;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Chips;

        /// <summary>The options shown, in order.</summary>
        public IReadOnlyList<string> Options => _options;

        /// <summary>Option <paramref name="i"/>'s rect.</summary>
        public Rect OptionRect(int i) => _rects[i];

        /// <inheritdoc/>
        public override float Measure(float width) => Height;

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (TextMeshProUGUI label in _labels)
            {
                Env.Texts.Return(label);
            }

            _labels.Clear();
            _rects.Clear();
            _options.Clear();
            _hover = -1;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Layout();
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            IReadOnlyList<string> options = Env.Binding.OptionsOf(Def.Bind);
            bool same = options != null && options.Count == _options.Count;
            for (int i = 0; same && i < options.Count; i++)
            {
                same = options[i] == _options[i];
            }

            if (!same)
            {
                Layout();
            }

            string value = Env.Binding.GetChoice(Def.Bind);
            for (int i = 0; i < _labels.Count; i++)
            {
                Env.Look.Style(_labels[i], _options[i] == value || i == _hover ? MenuTextRole.Highlight : MenuTextRole.Ink, MenuLook.SmallSize + 3f);
            }
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            string value = Env.Binding.GetChoice(Def.Bind);
            for (int i = 0; i < _rects.Count; i++)
            {
                bool on = _options[i] == value;
                g.Fill(_rects[i], on ? OnFill : OffFill);
                ScrollViewWidget.Outline(g, _rects[i], on || (focused && i == _hover) ? CardListView.Gold : ScrollViewWidget.PaneLine, on ? 2f : 1f);
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            for (int i = 0; i < _rects.Count; i++)
            {
                if (_rects[i].Contains(at))
                {
                    _hover = i;
                    if (Enabled)
                    {
                        Env.Binding.SetChoice(Def.Bind, _options[i]);
                    }

                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_options.Count == 0 || (key != MenuKey.Left && key != MenuKey.Right))
            {
                return false;
            }

            int at = _options.IndexOf(Env.Binding.GetChoice(Def.Bind));
            int next = Mathf.Clamp(at + (key == MenuKey.Right ? 1 : -1), 0, _options.Count - 1);
            if (next == at || !Enabled)
            {
                return false;
            }

            _hover = next;
            Env.Binding.SetChoice(Def.Bind, _options[next]);
            return true;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent) => _parent = parent;

        private void Layout()
        {
            IReadOnlyList<string> options = Env.Binding.OptionsOf(Def.Bind);
            _options.Clear();
            for (int i = 0; options != null && i < options.Count; i++)
            {
                _options.Add(options[i]);
            }

            while (_labels.Count < _options.Count)
            {
                TextMeshProUGUI label = Label(_parent, MenuTextRole.Ink, MenuLook.SmallSize + 3f);
                label.alignment = TextAlignmentOptions.Center;
                _labels.Add(label);
            }

            while (_labels.Count > _options.Count)
            {
                Env.Texts.Return(_labels[_labels.Count - 1]);
                _labels.RemoveAt(_labels.Count - 1);
            }

            _rects.Clear();
            float x = Rect.x;
            for (int i = 0; i < _options.Count; i++)
            {
                string key = (Def.Id ?? Def.Bind) + "." + _options[i];
                string text = Env.Look.Has(key) ? Env.Look.Get(key) : _options[i];
                SetText(_labels[i], text);
                float w = Mathf.Ceil(_labels[i].GetPreferredValues(text).x) + (2f * Pad);
                var r = new Rect(x, Rect.y + 1f, w, Rect.height - 2f);
                _rects.Add(r);
                TextPool.Place(_labels[i], r);
                x += w + Space;
            }
        }
    }
}
