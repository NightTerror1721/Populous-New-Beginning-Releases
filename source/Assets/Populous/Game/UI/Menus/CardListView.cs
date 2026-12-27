using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A list of cards over an <see cref="IMenuCards"/> binding (plan F17.3, the Load / Save mock-up): a picture, a title,
    /// a subtitle, coloured chips and two right-aligned facts per row, group headers between them. Only the visible rows
    /// have labels and pictures (<see cref="VirtualList{TView}"/>); a press (or Enter on the focused row) runs the row
    /// template's action with <c>{row.x}</c> substituted.
    /// </summary>
    public sealed class CardListView : WidgetView
    {
        /// <summary>A row's height, px (the card and its gap).</summary>
        public const float CardHeight = 88f;

        /// <summary>A card's picture side, px.</summary>
        public const float ThumbSide = 66f;

        private const float Gap = 6f;
        private const float ChipHeight = 18f;
        private const int MaxChips = 4;

        internal static readonly Color32 CardFill = new Color32(0, 0, 0, 70);
        internal static readonly Color32 CardLine = new Color32(0x7a, 0x5a, 0x2a, 160);
        internal static readonly Color32 SelectedFill = new Color32(0xf0, 0xc3, 0x5a, 46);
        internal static readonly Color32 Gold = new Color32(0xf0, 0xc3, 0x5a, 255);

        private readonly List<CardSlot> _all = new List<CardSlot>();
        private VirtualList<CardSlot> _list;
        private RectTransform _viewport;
        private IMenuCards _rows;
        private int _rowsVersion = -1;
        private int _focus = -1;
        private bool _dragging;
        private float _grab;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.CardList;

        /// <inheritdoc/>
        public override bool Focusable => Enabled && _rows != null && _rows.Count > 0;

        /// <summary>The rows' scroll state.</summary>
        public VirtualList<CardSlot> Rows => _list;

        /// <summary>The focused row, −1 none.</summary>
        public int FocusItem => _focus;

        /// <inheritdoc/>
        public override float MinHeight => 2f * CardHeight;

        private Rect Viewport => new Rect(Rect.x, Rect.y, Rect.width - ScrollBarLook.Thickness - 4f, Rect.height);

        private Rect BarRect => new Rect(Rect.xMax - ScrollBarLook.Thickness, Rect.y, ScrollBarLook.Thickness, Rect.height);

        /// <inheritdoc/>
        public override float Measure(float width)
        {
            int rows = Def.Rows > 0 ? Def.Rows : 8; // a local: ?: after a computed operand miscompiles under IL2CPP
            return rows * CardHeight;
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            _list?.Clear();
            foreach (CardSlot slot in _all)
            {
                slot.Release(Env.Texts);
            }

            _all.Clear();
            if (_viewport != null)
            {
                ScreenView.Drop(_viewport.gameObject);
                _viewport = null;
            }

            _list = null;
            _rows = null;
            _rowsVersion = -1;
            _focus = -1;
            _dragging = false;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Rect v = Viewport;
            _viewport.anchoredPosition = new Vector2(v.x, -v.y);
            _viewport.sizeDelta = v.size;
            Reload();
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            Rect v = Viewport;
            for (int item = _list.FirstVisible; _rows != null && item < _list.EndVisible; item++)
            {
                if (!(_list.ViewOf(item) is CardSlot slot))
                {
                    continue;
                }

                Rect card = Card(slot);
                if (slot.IsHeader)
                {
                    Clip(g, new Rect(card.x, card.yMax - 2f, card.width, 2f), v, CardLine);
                    continue;
                }

                bool selected = _rows.Selected(item);
                Clip(g, card, v, selected ? SelectedFill : CardFill);
                Color32 line = selected ? Gold : item == _focus && focused ? new Color32(0xf0, 0xc3, 0x5a, 160) : CardLine;
                ClipOutline(g, card, v, line, selected ? 2f : 1f);
                Rect thumb = Thumb(card);
                Clip(g, thumb, v, new Color32(6, 16, 26, 255));
                if (slot.Damaged)
                {
                    Clip(g, thumb, v, new Color32(0x6a, 0x12, 0x0c, 255));
                }

                ClipOutline(g, thumb, v, new Color32(0, 0, 0, 200), 1f);
                for (int i = 0; i < slot.ChipCount; i++)
                {
                    Rect chip = slot.ChipRect(i);
                    Color32 c = slot.ChipColour(i);
                    Clip(g, chip, v, new Color32(c.r, c.g, c.b, 60));
                    ClipOutline(g, chip, v, new Color32(c.r, c.g, c.b, 220), 1f);
                }
            }

            if (_list.Scroll.Shown)
            {
                ScrollBarLook.Draw(g, BarRect, _list.Scroll, true, focused, !Env.FrontEnd);
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            IMenuCards rows = Env.Binding.Rows(Def.Bind) as IMenuCards;
            if (rows != _rows || (rows != null && rows.Version != _rowsVersion))
            {
                Reload();
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (_list.Scroll.Shown && BarRect.Contains(at))
            {
                _dragging = ScrollBarLook.Press(_list.Scroll, at.y - BarRect.y, BarRect.height, out _grab);
                _list.Layout(true);
                return true;
            }

            int item = ItemAt(at);
            if (item >= 0)
            {
                _focus = item;
                Activate(item);
            }

            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at)
        {
            if (_dragging && _list.Scroll.DragThumb(at.y - BarRect.y - _grab, BarRect.height))
            {
                _list.Layout(true);
            }
        }

        /// <inheritdoc/>
        public override void Release() => _dragging = false;

        /// <inheritdoc/>
        public override bool Wheel(float notches, bool shift)
        {
            if (shift || !_list.Scroll.Wheel(notches))
            {
                return false;
            }

            _list.Layout(true);
            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_rows == null || _rows.Count == 0)
            {
                return false;
            }

            if (_focus < 0)
            {
                // Keys start from the selected card (the screen opens with one selected and nothing focused).
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (!IsHeader(i) && _rows.Selected(i))
                    {
                        _focus = i;
                        break;
                    }
                }
            }

            switch (key)
            {
                case MenuKey.Up when _focus > 0:
                    Focus(_focus - 1, true);
                    return true;
                case MenuKey.Down when _focus + 1 < _rows.Count:
                    Focus(_focus + 1, true);
                    return true;
                case MenuKey.Accept when _focus >= 0:
                    Activate(_focus);
                    return true;
            }

            return false;
        }

        /// <summary>Focuses row <paramref name="item"/>, scrolls it into view and, when <paramref name="select"/>, selects it (a card's action runs; a header's does not).</summary>
        public void Focus(int item, bool select)
        {
            _focus = item;
            if (_list.Reveal(item))
            {
                _list.Layout(true);
            }

            // Moving onto the selected card only shows it: a second activation of the selected row means "use it" (load / save).
            if (select && !IsHeader(item) && !_rows.Selected(item))
            {
                Activate(item);
            }
        }

        /// <summary>The row under <paramref name="at"/>, −1 none.</summary>
        public int ItemAt(Vector2 at)
        {
            Rect v = Viewport;
            if (_rows == null || !v.Contains(at))
            {
                return -1;
            }

            int item = (int)((at.y - v.y + _list.Scroll.Offset) / CardHeight);
            return item >= 0 && item < _rows.Count ? item : -1;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            var go = new GameObject("Card viewport", typeof(RectTransform), typeof(RectMask2D));
            go.transform.SetParent(parent, false);
            _viewport = (RectTransform)go.transform;
            _viewport.anchorMin = _viewport.anchorMax = _viewport.pivot = new Vector2(0f, 1f);
            _list = new VirtualList<CardSlot>(() =>
            {
                var slot = new CardSlot();
                _all.Add(slot);
                return slot;
            })
            {
                Bind = BindRow,
                Park = s => s.Hide(),
            };
            _list.Scroll.Mode = Def.ScrollBar;
        }

        private void Reload()
        {
            _rows = Env.Binding.Rows(Def.Bind) as IMenuCards;
            _rowsVersion = _rows != null ? _rows.Version : -1;
            _list.SetContent(_rows != null ? _rows.Count : 0, CardHeight, Viewport.height);
            if (_focus >= _list.ItemCount)
            {
                _focus = _list.ItemCount - 1;
            }

            _list.Layout(true);
        }

        private bool IsHeader(int item) => !string.IsNullOrEmpty(_rows?.Cell(item, "header"));

        // A card's rect in the widget's frame (the slot's rect is in the viewport's, scrolled).
        private Rect Card(CardSlot slot)
        {
            Rect v = Viewport;
            return new Rect(v.x + slot.Rect.x, v.y + slot.Rect.y + (Gap * 0.5f), slot.Rect.width, slot.Rect.height - Gap);
        }

        private static Rect Thumb(Rect card) => new Rect(card.x + 10f, card.y + ((card.height - ThumbSide) * 0.5f), ThumbSide, ThumbSide);

        private void BindRow(CardSlot slot, int item, float top, int column)
        {
            Rect v = Viewport;
            slot.Rect = new Rect(0f, top, v.width, CardHeight);
            string header = _rows.Cell(item, "header");
            if (!string.IsNullOrEmpty(header))
            {
                slot.ShowHeader(Env, _viewport, header, new Rect(8f, top, v.width - 16f, CardHeight));
                return;
            }

            // Laid out in the viewport's frame: the card from the slot's top, its gap split above and below.
            var card = new Rect(0f, top + (Gap * 0.5f), v.width, CardHeight - Gap);
            Rect thumb = Thumb(card);
            float textX = thumb.xMax + 12f, rightW = 120f;
            float textW = card.width - (textX - card.x) - rightW - 12f;
            slot.ShowCard(Env, _viewport, _rows, item);
            slot.At(new Vector2(v.x, v.y));
            slot.Place(thumb, new Rect(textX, card.y + 6f, textW, 24f), new Rect(textX, card.y + 30f, textW, 18f),
                new Rect(card.xMax - rightW - 10f, card.y + 10f, rightW, 18f), new Rect(card.xMax - rightW - 10f, card.y + 30f, rightW, 18f));
            float cx = textX;
            int chips = Math.Min(MaxChips, _rows.ChipCount(item));
            for (int i = 0; i < chips; i++)
            {
                MenuTag tag = _rows.Chip(item, i);
                float w = slot.SetChip(Env, _viewport, i, tag, cx, card.y + card.height - ChipHeight - 8f, ChipHeight);
                cx += w + 6f;
            }

            slot.HideChipsFrom(chips);
        }

        private void Activate(int item)
        {
            string action = Def.RowTemplate?.Action ?? Def.Action;
            if (action != null && _rows != null)
            {
                Env.Run(RowText.Substitute(action, _rows, item), Def.RowTemplate?.Confirm ?? Def.Confirm);
            }
        }

        // Fills r cut to the viewport v (the card graphic is not masked; the labels and pictures are).
        internal static void Clip(MenuGraphic g, Rect r, Rect v, Color32 colour)
        {
            float x0 = Mathf.Max(r.x, v.x), y0 = Mathf.Max(r.y, v.y), x1 = Mathf.Min(r.xMax, v.xMax), y1 = Mathf.Min(r.yMax, v.yMax);
            if (x1 > x0 && y1 > y0)
            {
                g.Fill(new Rect(x0, y0, x1 - x0, y1 - y0), colour);
            }
        }

        internal static void ClipOutline(MenuGraphic g, Rect r, Rect v, Color32 colour, float width)
        {
            Clip(g, new Rect(r.x, r.y, r.width, width), v, colour);
            Clip(g, new Rect(r.x, r.yMax - width, r.width, width), v, colour);
            Clip(g, new Rect(r.x, r.y + width, width, r.height - (2f * width)), v, colour);
            Clip(g, new Rect(r.xMax - width, r.y + width, width, r.height - (2f * width)), v, colour);
        }

        /// <summary>One visible card: its labels, picture and chips, parked with it.</summary>
        public sealed class CardSlot
        {
            private readonly List<TextMeshProUGUI> _chips = new List<TextMeshProUGUI>(MaxChips);
            private readonly List<Rect> _chipRects = new List<Rect>(MaxChips);
            private readonly List<Color32> _chipColours = new List<Color32>(MaxChips);
            private TextMeshProUGUI _title;
            private TextMeshProUGUI _subtitle;
            private TextMeshProUGUI _right1;
            private TextMeshProUGUI _right2;
            private TextMeshProUGUI _mark;
            private RawImage _thumb;

            /// <summary>Where it is in the viewport (y from the viewport's top, scrolled).</summary>
            public Rect Rect { get; set; }

            /// <summary>True when it shows a group header.</summary>
            public bool IsHeader { get; private set; }

            /// <summary>True when its item is damaged (the red "!" picture).</summary>
            public bool Damaged { get; private set; }

            /// <summary>Chips shown.</summary>
            public int ChipCount { get; private set; }

            /// <summary>The title label (tests).</summary>
            public TextMeshProUGUI Title => _title;

            /// <summary>The picture (tests).</summary>
            public RawImage Picture => _thumb;

            internal Rect ChipRect(int i) => _chipRects[i];

            internal Color32 ChipColour(int i) => _chipColours[i];

            internal void ShowHeader(WidgetEnv env, RectTransform viewport, string text, Rect r)
            {
                Make(env, viewport);
                IsHeader = true;
                Damaged = false;
                ChipCount = 0;
                Show(false);
                _title.gameObject.SetActive(true);
                env.Look.Style(_title, MenuTextRole.Ink, MenuLook.ItemSize);
                _title.alignment = TextAlignmentOptions.BottomLeft;
                Set(_title, text, new Rect(r.x, r.yMax - 34f, r.width, 28f));
                HideChipsFrom(0);
            }

            internal void ShowCard(WidgetEnv env, RectTransform viewport, IMenuCards rows, int item)
            {
                Make(env, viewport);
                IsHeader = false;
                Damaged = rows.Damaged(item);
                Show(true);
                env.Look.Style(_title, MenuTextRole.Ink, MenuLook.ItemSize);
                env.Look.Style(_subtitle, MenuTextRole.Ink, MenuLook.SmallSize + 1f);
                env.Look.Style(_right1, MenuTextRole.Ink, MenuLook.SmallSize + 1f);
                env.Look.Style(_right2, MenuTextRole.Ink, MenuLook.SmallSize + 1f);
                env.Look.Style(_mark, MenuTextRole.Title, 40f);
                _title.alignment = TextAlignmentOptions.MidlineLeft;
                _subtitle.alignment = TextAlignmentOptions.MidlineLeft;
                _right1.alignment = _right2.alignment = TextAlignmentOptions.MidlineRight;
                _subtitle.color = _right1.color = _right2.color = new Color(0.78f, 0.72f, 0.6f, 1f);
                SetText(_title, rows.Cell(item, "title"));
                SetText(_subtitle, rows.Cell(item, "subtitle"));
                SetText(_right1, rows.Cell(item, "right1"));
                SetText(_right2, rows.Cell(item, "right2"));
                Texture t = rows.Thumbnail(item);
                _thumb.texture = t;
                _thumb.enabled = t != null && !Damaged;
                _mark.gameObject.SetActive(Damaged);
                SetText(_mark, "!");
            }

            internal void Place(Rect thumb, Rect title, Rect subtitle, Rect right1, Rect right2)
            {
                _thumb.rectTransform.anchoredPosition = new Vector2(thumb.x + 1f, -(thumb.y + 1f));
                _thumb.rectTransform.sizeDelta = new Vector2(thumb.width - 2f, thumb.height - 2f);
                TextPool.Place(_title, title);
                TextPool.Place(_subtitle, subtitle);
                TextPool.Place(_right1, right1);
                TextPool.Place(_right2, right2);
                _mark.alignment = TextAlignmentOptions.Center;
                TextPool.Place(_mark, thumb);
            }

            // Chip i at (x, y): its label sized to its text; returns its width. Its rect is kept in the widget's frame.
            internal float SetChip(WidgetEnv env, RectTransform viewport, int i, MenuTag tag, float x, float y, float height)
            {
                while (_chips.Count <= i)
                {
                    TextMeshProUGUI label = env.Texts.Get(viewport);
                    _chips.Add(label);
                    _chipRects.Add(default);
                    _chipColours.Add(default);
                }

                TextMeshProUGUI chip = _chips[i];
                chip.gameObject.SetActive(true);
                env.Look.Style(chip, MenuTextRole.Ink, MenuLook.SmallSize - 1f);
                chip.alignment = TextAlignmentOptions.Center;
                SetText(chip, tag.Text);
                float w = Mathf.Ceil(chip.GetPreferredValues(tag.Text ?? string.Empty).x) + 14f;
                var r = new Rect(x, y, w, height);
                TextPool.Place(chip, r);
                Rect inWidget = r;
                inWidget.position += _offset;
                _chipRects[i] = inWidget;
                _chipColours[i] = new Color32((byte)(tag.Rgb >> 16), (byte)(tag.Rgb >> 8), (byte)tag.Rgb, 255);
                ChipCount = Math.Max(ChipCount, i + 1);
                return w;
            }

            internal void HideChipsFrom(int count)
            {
                for (int i = count; i < _chips.Count; i++)
                {
                    _chips[i].gameObject.SetActive(false);
                }

                ChipCount = count;
            }

            // The viewport's place in the widget's frame (chip rects are drawn by the widget's graphic).
            private Vector2 _offset;

            internal void At(Vector2 viewportOrigin) => _offset = viewportOrigin;

            internal void Hide()
            {
                Show(false);
                HideChipsFrom(0);
            }

            internal void Release(TextPool pool)
            {
                foreach (TextMeshProUGUI c in _chips)
                {
                    pool.Return(c);
                }

                _chips.Clear();
                _chipRects.Clear();
                _chipColours.Clear();
                if (_title != null)
                {
                    pool.Return(_title);
                    pool.Return(_subtitle);
                    pool.Return(_right1);
                    pool.Return(_right2);
                    pool.Return(_mark);
                    _title = _subtitle = _right1 = _right2 = _mark = null;
                }

                if (_thumb != null)
                {
                    ScreenView.Drop(_thumb.gameObject);
                    _thumb = null;
                }
            }

            private void Make(WidgetEnv env, RectTransform viewport)
            {
                if (_title != null)
                {
                    return;
                }

                _thumb = ScreenView.NewRect("Card picture", viewport).gameObject.AddComponent<RawImage>();
                _thumb.raycastTarget = false;
                _title = env.Texts.Get(viewport);
                _subtitle = env.Texts.Get(viewport);
                _right1 = env.Texts.Get(viewport);
                _right2 = env.Texts.Get(viewport);
                _mark = env.Texts.Get(viewport);
            }

            private void Show(bool on)
            {
                if (_title == null)
                {
                    return;
                }

                _title.gameObject.SetActive(on);
                _subtitle.gameObject.SetActive(on);
                _right1.gameObject.SetActive(on);
                _right2.gameObject.SetActive(on);
                _mark.gameObject.SetActive(on && Damaged);
                _thumb.enabled = on && _thumb.texture != null && !Damaged;
            }

            private static void Set(TextMeshProUGUI label, string text, Rect r)
            {
                SetText(label, text);
                TextPool.Place(label, r);
            }

            private static void SetText(TextMeshProUGUI label, string text)
            {
                text = text ?? string.Empty;
                if (!string.Equals(label.text, text, StringComparison.Ordinal))
                {
                    label.text = text;
                }
            }
        }
    }
}
