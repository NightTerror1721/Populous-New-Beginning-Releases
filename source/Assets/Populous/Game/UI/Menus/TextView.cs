using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>A text (its label or bound text), wrapped; scrolls when it says so (D21).</summary>
    public sealed class TextView : WidgetView
    {
        private TextMeshProUGUI _label;
        private RectTransform _viewport;
        private ScrollBar _scroll;
        private bool _dragging;
        private float _grab;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Text;

        /// <inheritdoc/>
        public override bool Focusable => _scroll != null && _scroll.Overflows;

        /// <summary>The scroll state, or null when it does not scroll.</summary>
        public ScrollBar Scroll => _scroll;

        /// <inheritdoc/>
        public override float Measure(float width)
        {
            ApplyStyle(); // measured in the size it is drawn at (a question is larger than a plain text)
            SetText(_label, Text());
            float h = _label.GetPreferredValues(_label.text, width - (Scrolls ? 14f : 0f), 0f).y;
            float max = Def.Rows > 0 ? Def.Rows * 16f : float.MaxValue;
            return Mathf.Min(h, max) + 4f;
        }

        private bool Scrolls => (Def.Scroll & ScrollAxis.Vertical) != 0;

        /// <summary>The text's preferred size wrapped at <paramref name="width"/> (dialog layout).</summary>
        public Vector2 Preferred(float width)
        {
            Refresh(false);
            return _label.GetPreferredValues(_label.text, width, 0f);
        }

        /// <summary>The preferred size of <paramref name="sample"/> in the text's style (a character cell).</summary>
        public Vector2 Preferred(string sample) => _label.GetPreferredValues(sample);

        /// <inheritdoc/>
        public override void Detach()
        {
            Free(ref _label);
            if (_viewport != null)
            {
                ScreenView.Drop(_viewport.gameObject);
                _viewport = null;
            }

            _scroll = null;
            _dragging = false;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            if (!Scrolls)
            {
                TextPool.Place(_label, rect);
                return;
            }

            float bar = 14f;
            _viewport.anchoredPosition = new Vector2(rect.x, -rect.y);
            _viewport.sizeDelta = new Vector2(rect.width - bar, rect.height);
            float content = _label.GetPreferredValues(_label.text, rect.width - bar, 0f).y;
            _scroll.SetContent(content, rect.height);
            PlaceContent();
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            if (_scroll != null && _scroll.Shown)
            {
                ScrollBarLook.Draw(g, BarRect, _scroll, true, focused, !Env.FrontEnd);
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            ApplyStyle();
            SetText(_label, Text());
        }

        /// <summary>The role, size, wrapping and alignment of the text for its screen.</summary>
        private void ApplyStyle()
        {
            bool ink = Env.Screen.Template == ScreenTemplate.Dialog;
            // A list menu's text is its question: as large as the answers; in game in the title's colour to read over the
            // slab, in the front end (no box, gold backdrop) in the answers' colour.
            bool question = Env.Screen.Template == ScreenTemplate.List;
            MenuTextRole role = ink ? MenuTextRole.Ink
                : question ? (Env.FrontEnd ? MenuTextRole.Normal : MenuTextRole.Title)
                : MenuTextRole.Plain;
            Env.Look.Style(_label, role, ink ? MenuLook.InkSize : question ? MenuLook.ItemSize : MenuLook.SmallSize);
            _label.textWrappingMode = TextWrappingModes.Normal;
            // A list menu's lines are centred (a question asked in the menu's own box); elsewhere a page of text.
            _label.alignment = question ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (PressLink(at))
            {
                return true;
            }

            if (_scroll == null || !_scroll.Shown || !BarRect.Contains(at))
            {
                return false;
            }

            _dragging = ScrollBarLook.Press(_scroll, at.y - BarRect.y, BarRect.height, out _grab);
            PlaceContent();
            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at)
        {
            if (_dragging && _scroll.DragThumb(at.y - BarRect.y - _grab, BarRect.height))
            {
                PlaceContent();
            }
        }

        /// <inheritdoc/>
        public override void Release() => _dragging = false;

        /// <inheritdoc/>
        public override bool Wheel(float notches, bool shift)
        {
            if (_scroll == null || shift || !_scroll.Wheel(notches))
            {
                return false;
            }

            PlaceContent();
            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_scroll == null || (key != MenuKey.Up && key != MenuKey.Down))
            {
                return false;
            }

            if (_scroll.ScrollBy(key == MenuKey.Up ? -16f : 16f))
            {
                PlaceContent();
                return true;
            }

            return false;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            if (Scrolls)
            {
                var go = new GameObject("Text viewport", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
                go.transform.SetParent(parent, false);
                _viewport = (RectTransform)go.transform;
                _viewport.anchorMin = _viewport.anchorMax = _viewport.pivot = new Vector2(0f, 1f);
                _scroll = new ScrollBar { Mode = Def.ScrollBar, Line = 16f };
                _label = Label(_viewport, MenuTextRole.Plain, MenuLook.SmallSize);
            }
            else
            {
                _label = Label(parent, MenuTextRole.Plain, MenuLook.SmallSize);
            }

            _label.textWrappingMode = TextWrappingModes.Normal;
        }

        /// <summary>The action a click on a rich-text link runs, with the link id as argument (<c>text.link:goto:x,z</c>).</summary>
        public const string LinkAction = "text.link";

        // A rich text's <link> at the press point (F13.11.6): runs LinkAction with its id. `at` is in the parent's virtual px,
        // y down; the label's local space has y up from its top-left (pivot), shifted by the scroll.
        private bool PressLink(Vector2 at)
        {
            if (_label == null || _label.textInfo == null || _label.textInfo.linkCount == 0 || Env.Run == null || !Rect.Contains(at))
            {
                return false;
            }

            float scrolled = _scroll != null ? _scroll.Offset : 0f;
            var local = new Vector2(at.x - Rect.x, -(at.y - Rect.y + scrolled));
            string id = LinkAt(_label.textInfo, local);
            if (id == null)
            {
                return false;
            }

            Env.Run(LinkAction + ":" + id, null);
            return true;
        }

        /// <summary>The id of the link whose characters cover <paramref name="local"/> (label space, y up), or null.</summary>
        public static string LinkAt(TMP_TextInfo info, Vector2 local)
        {
            for (int l = 0; l < info.linkCount; l++)
            {
                TMP_LinkInfo link = info.linkInfo[l];
                for (int c = link.linkTextfirstCharacterIndex; c < link.linkTextfirstCharacterIndex + link.linkTextLength && c < info.characterCount; c++)
                {
                    TMP_CharacterInfo ch = info.characterInfo[c];
                    TMP_LineInfo line = info.lineInfo[ch.lineNumber];
                    if (local.x >= ch.bottomLeft.x && local.x <= ch.topRight.x && local.y >= line.descender && local.y <= line.ascender)
                    {
                        return link.GetLinkID();
                    }
                }
            }

            return null;
        }

        private Rect BarRect => new Rect(Rect.xMax - ScrollBarLook.Thickness, Rect.y, ScrollBarLook.Thickness, Rect.height);

        private void PlaceContent()
        {
            float content = _scroll.Total;
            TextPool.Place(_label, new Rect(0f, -_scroll.Offset, _viewport.sizeDelta.x, content));
        }

        private string Text() => Def.Bind != null && Env.Binding.Has(Def.Bind) ? Env.Binding.GetText(Def.Bind) ?? string.Empty : TextOf(Def.Label);
    }
}
