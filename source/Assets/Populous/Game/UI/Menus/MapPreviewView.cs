using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A <c>mapPreview</c> (plan F19.5.5 / F19.5.6): the picture of an <see cref="IMenuPreview"/> binding, square, with a
    /// numbered chip on each marker (a map's start sites, in their seat's colour); a press on a chip goes to the source
    /// (the skirmish screen gives that site to the selected seat).
    /// </summary>
    public sealed class MapPreviewView : WidgetView
    {
        /// <summary>A marker chip's side, px.</summary>
        public const float ChipSide = 26f;

        private readonly List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();
        private RawImage _image;
        private MenuGraphic _chips;
        private RectTransform _parent;
        private int _version = -1;
        private int _pressed = -1;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.MapPreview;

        /// <inheritdoc/>
        public override bool Focusable => false;

        /// <inheritdoc/>
        public override float Measure(float width) => Mathf.Max(64f, width);

        /// <summary>The picture's rect (the widget's, inset by its frame).</summary>
        public Rect Picture => new Rect(Rect.x + 2f, Rect.y + 2f, Rect.width - 4f, Rect.height - 4f);

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (TextMeshProUGUI label in _labels)
            {
                Env.Texts.Return(label);
            }

            _labels.Clear();
            if (_image != null)
            {
                ScreenView.Drop(_image.gameObject);
                ScreenView.Drop(_chips.gameObject);
                _image = null;
                _chips = null;
            }

            _version = -1;
            _pressed = -1;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Rect p = Picture;
            _image.rectTransform.anchoredPosition = new Vector2(p.x, -p.y);
            _image.rectTransform.sizeDelta = p.size;
            _chips.rectTransform.sizeDelta = new Vector2(rect.xMax, rect.yMax);
            _version = -1; // the chips follow
        }

        /// <inheritdoc/>
        public override bool Tick(float seconds)
        {
            IMenuPreview preview = Env.Binding.Preview(Def.Bind);
            if (preview == null)
            {
                return false;
            }

            preview.Tick(seconds);
            return preview.Version != _version;
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            IMenuPreview preview = Env.Binding.Preview(Def.Bind);
            Texture texture = preview?.Texture;
            if (_image.texture != texture)
            {
                _image.texture = texture;
            }

            _image.enabled = texture != null;
            int count = preview?.MarkerCount ?? 0;
            while (_labels.Count < count)
            {
                TextMeshProUGUI t = Label(_parent, MenuTextRole.Ink, MenuLook.SmallSize + 2f);
                t.alignment = TextAlignmentOptions.Center;
                _labels.Add(t);
            }

            while (_labels.Count > count)
            {
                Env.Texts.Return(_labels[_labels.Count - 1]);
                _labels.RemoveAt(_labels.Count - 1);
            }

            for (int i = 0; i < count; i++)
            {
                Env.Look.Style(_labels[i], MenuTextRole.Ink, MenuLook.SmallSize + 2f);
                SetText(_labels[i], preview.MarkerText(i) ?? string.Empty);
                TextPool.Place(_labels[i], ChipRect(preview, i));
            }

            _version = preview?.Version ?? 0;
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            g.Fill(Rect, new Color32(6, 16, 26, 255));
            ScrollViewWidget.Outline(g, Rect, ScrollViewWidget.PaneLine, 2f);
            _chips.Clear(); // over the picture (the column's graphic draws under it)
            IMenuPreview preview = Env.Binding.Preview(Def.Bind);
            Rect p = Picture;
            float k = p.width / 256f;
            for (int i = 0; preview != null && i < preview.DotCount; i++)
            {
                // The map's objects: small dots over the terrain (drawn by the UI, so the terrain is not drawn again).
                Vector2 at = preview.DotAt(i);
                float side = Mathf.Max(2f, Mathf.Round(preview.DotSize(i) * k));
                _chips.Fill(new Rect(Mathf.Round(p.x + (Mathf.Clamp01(at.x) * p.width) - (side * 0.5f)), Mathf.Round(p.y + (Mathf.Clamp01(at.y) * p.height) - (side * 0.5f)), side, side), preview.DotColour(i));
            }

            for (int i = 0; preview != null && i < preview.MarkerCount; i++)
            {
                Rect chip = ChipRect(preview, i);
                _chips.Fill(chip, preview.MarkerColour(i));
                ScrollViewWidget.Outline(_chips, chip, i == _pressed ? new Color32(0xf0, 0xc3, 0x5a, 255) : new Color32(0, 0, 0, 200), 2f);
            }
        }

        /// <summary>The marker under <paramref name="at"/>, −1 none.</summary>
        public int MarkerAt(Vector2 at)
        {
            IMenuPreview preview = Env.Binding.Preview(Def.Bind);
            for (int i = (preview?.MarkerCount ?? 0) - 1; i >= 0; i--)
            {
                Rect chip = ChipRect(preview, i);
                if (new Rect(chip.x - 4f, chip.y - 4f, chip.width + 8f, chip.height + 8f).Contains(at))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            _pressed = MarkerAt(at);
            return true;
        }

        /// <inheritdoc/>
        public override void Release()
        {
            int i = _pressed;
            _pressed = -1;
            IMenuPreview preview = Env.Binding.Preview(Def.Bind);
            if (i >= 0 && preview != null && i < preview.MarkerCount && Enabled)
            {
                preview.Press(i);
            }
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _parent = parent;
            _image = ScreenView.NewRect("Map preview", parent).gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.enabled = false;
            _chips = ScreenView.NewRect("Map preview markers", parent).gameObject.AddComponent<MenuGraphic>();
            _chips.raycastTarget = false;
            _chips.Use(Env.Look.Atlas);
        }

        private Rect ChipRect(IMenuPreview preview, int i)
        {
            Rect p = Picture;
            Vector2 at = preview.MarkerAt(i);
            float x = p.x + (Mathf.Clamp01(at.x) * p.width), y = p.y + (Mathf.Clamp01(at.y) * p.height);
            return new Rect(Mathf.Round(x - (ChipSide * 0.5f)), Mathf.Round(y - (ChipSide * 0.5f)), ChipSide, ChipSide);
        }
    }
}
