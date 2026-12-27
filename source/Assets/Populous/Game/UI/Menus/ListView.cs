using System;
using System.Collections.Generic;
using System.Text;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A list, grid or table over a row source (D21): only the visible rows have labels (<see cref="VirtualList{TView}"/>), a
    /// vertical bar when they overflow, a header row for tables; a row's press (or Enter on the focused one) runs the row
    /// template's action with <c>{row.x}</c> substituted.
    /// </summary>
    public sealed class ListView : WidgetView
    {
        private const float GridCell = 96f;

        private WidgetKind _kind = WidgetKind.List;
        private VirtualList<RowSlot> _list;
        private readonly List<TextMeshProUGUI> _headers = new List<TextMeshProUGUI>();
        private RectTransform _viewport;
        private IMenuRows _rows;
        private int _rowsVersion = -1;
        private int _focus = -1;
        private bool _dragging;
        private float _grab;

        /// <inheritdoc/>
        public override WidgetKind Kind => _kind;

        /// <inheritdoc/>
        public override bool Focusable => Enabled && _rows != null && _rows.Count > 0;

        /// <summary>The rows' scroll state.</summary>
        public VirtualList<RowSlot> Rows => _list;

        /// <summary>The focused item, −1 none.</summary>
        public int FocusItem => _focus;

        // The least a table's rows shrink to so that all of them show.
        private const float TightRow = 17f;

        private float FullRowHeight => _kind == WidgetKind.Grid ? 24f : Env != null && Env.Dark ? 28f : _kind == WidgetKind.Table ? 20f : 18f;

        // A table made for all its rows closes them up a little before it scrolls.
        private float RowHeight
        {
            get
            {
                float full = FullRowHeight;
                if (_kind != WidgetKind.Table || _rows == null || _rows.Count == 0 || _rows.Count > Def.Rows)
                {
                    return full;
                }

                float each = Viewport.height / _rows.Count;
                return each >= TightRow && each < full ? each : full;
            }
        }

        internal float HeaderHeight => _kind == WidgetKind.Table ? 18f : 0f;

        private int ColumnCount => _kind == WidgetKind.Table && Def.Columns != null ? Def.Columns.Length : 1;

        private Rect Viewport => new Rect(Inner.x, Inner.y + HeaderHeight, Inner.width - ScrollBarLook.Thickness - 2f, Inner.height - HeaderHeight);

        private Rect BarRect => new Rect(Inner.xMax - ScrollBarLook.Thickness, Inner.y + HeaderHeight, ScrollBarLook.Thickness, Inner.height - HeaderHeight);

        // The frame of tables and lists (screens.json boxes listTiles): feboxes in the front end, none inside an in-game slab.
        private Data.Ui.BoxStyle Style => Env.Box ?? Data.Ui.BoxStyle.Default(Env.FrontEnd ? Data.Ui.BoxContext.FrontEnd : Data.Ui.BoxContext.InGame);

        private float Inset => Style.ListTiles != Data.Ui.BoxTiles.None && !Env.Dark ? 10f : 0f;

        private Rect Inner => new Rect(Rect.x + Inset, Rect.y + Inset, Rect.width - (2f * Inset), Rect.height - (2f * Inset));

        /// <summary>The least height it shrinks to (frame, header, two rows).</summary>
        public override float MinHeight => (2f * Inset) + HeaderHeight + (2f * FullRowHeight);

        /// <summary>Sets the pool kind (list, grid or table).</summary>
        public void As(WidgetKind kind) => _kind = kind;

        /// <inheritdoc/>
        public override float Measure(float width)
        {
            int rows = Def.Rows > 0 ? Def.Rows : 8; // a local: ?: after a computed operand miscompiles under IL2CPP
            return (2f * Inset) + HeaderHeight + (rows * FullRowHeight);
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            if (_list != null)
            {
                _list.Clear();
                foreach (RowSlot slot in _all)
                {
                    slot.Release(Env.Texts);
                }
            }

            _all.Clear();
            foreach (TextMeshProUGUI h in _headers)
            {
                Env.Texts.Return(h);
            }

            _headers.Clear();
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

        private readonly List<RowSlot> _all = new List<RowSlot>();

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Rect v = Viewport;
            _viewport.anchoredPosition = new Vector2(v.x, -v.y);
            _viewport.sizeDelta = v.size;
            if (_kind == WidgetKind.Table)
            {
                float w = v.width / Mathf.Max(1, ColumnCount);
                for (int i = 0; i < _headers.Count; i++)
                {
                    TextPool.Place(_headers[i], new Rect(Inner.x + (i * w) + 4f, Inner.y, w - 8f, HeaderHeight));
                }
            }

            Reload(true);
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            Data.Ui.BoxStyle style = Style;
            if (style.ListTiles != Data.Ui.BoxTiles.None && !Env.Dark)
            {
                g.Box(style.ListTiles, Rect, new Color32(255, 255, 255, (byte)Mathf.Clamp(style.ListOpacity, 0, 255)));
            }
            else
            {
                g.Fill(Viewport, new Color32(0, 0, 0, 70));
            }

            if (_kind == WidgetKind.Table)
            {
                g.Nine(ScrollBarLook.Bevel, new Rect(Inner.x, Inner.y + HeaderHeight - 5f, Viewport.width, 4f), new Color32(255, 255, 255, 200));
            }

            if (_focus >= 0 && _list.ViewOf(_focus) is RowSlot slot)
            {
                Rect v = Viewport;
                Rect r = new Rect(v.x + slot.Rect.x, v.y + slot.Rect.y, slot.Rect.width, slot.Rect.height);
                float top = Mathf.Max(r.y, v.y), bottom = Mathf.Min(r.yMax, v.yMax);
                if (bottom > top)
                {
                    g.Fill(new Rect(r.x, top, r.width, bottom - top), focused ? new Color32(255, 220, 120, 80) : new Color32(255, 220, 120, 40));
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
            if (_kind == WidgetKind.Table)
            {
                for (int i = 0; i < _headers.Count; i++)
                {
                    Env.Look.Style(_headers[i], MenuTextRole.Title, MenuLook.SmallSize);
                    string key = (Def.Label ?? Def.Bind) + "." + Def.Columns[i];
                    SetText(_headers[i], Env.Look.Has(key) ? Env.Look.Get(key) : Def.Columns[i]);
                }
            }

            IMenuRows rows = Env.Binding.Rows(Def.Bind);
            if (rows != _rows || (rows != null && rows.Version != _rowsVersion))
            {
                Reload(true);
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
            if (item < 0)
            {
                return true;
            }

            _focus = item;
            Activate(item);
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

            int step = _kind == WidgetKind.Grid ? _list.Columns : 1;
            switch (key)
            {
                case MenuKey.Up when _focus - step >= 0:
                    Focus(_focus - step);
                    return true;
                case MenuKey.Down when _focus + step < _rows.Count:
                    Focus(_focus < 0 ? 0 : _focus + step);
                    return true;
                case MenuKey.Left when _kind == WidgetKind.Grid && _focus > 0:
                    Focus(_focus - 1);
                    return true;
                case MenuKey.Right when _kind == WidgetKind.Grid && _focus + 1 < _rows.Count:
                    Focus(_focus + 1);
                    return true;
                case MenuKey.Accept when _focus >= 0:
                    Activate(_focus);
                    return true;
            }

            return false;
        }

        /// <summary>Focuses item <paramref name="item"/> and scrolls it into view (keyboard).</summary>
        public void Focus(int item)
        {
            _focus = item;
            if (_list.Reveal(item))
            {
                _list.Layout(true);
            }
        }

        /// <summary>The item under <paramref name="at"/>, −1 none.</summary>
        public int ItemAt(Vector2 at)
        {
            Rect v = Viewport;
            if (_rows == null || !v.Contains(at))
            {
                return -1;
            }

            int row = (int)((at.y - v.y + _list.Scroll.Offset) / RowHeight);
            int col = Mathf.Clamp((int)((at.x - v.x) / Mathf.Max(1f, v.width / _list.Columns)), 0, _list.Columns - 1);
            int item = _kind == WidgetKind.Grid ? (row * _list.Columns) + col : row;
            return item >= 0 && item < _rows.Count ? item : -1;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            var go = new GameObject("List viewport", typeof(RectTransform), typeof(RectMask2D));
            go.transform.SetParent(parent, false);
            _viewport = (RectTransform)go.transform;
            _viewport.anchorMin = _viewport.anchorMax = _viewport.pivot = new Vector2(0f, 1f);
            _list = new VirtualList<RowSlot>(() =>
            {
                var slot = new RowSlot();
                _all.Add(slot);
                return slot;
            })
            {
                Bind = BindRow,
                Park = s => s.Hide(),
            };
            _list.Scroll.Mode = Def.ScrollBar;
            if (_kind == WidgetKind.Table && Def.Columns != null)
            {
                for (int i = 0; i < Def.Columns.Length; i++)
                {
                    TextMeshProUGUI header = Label(parent, MenuTextRole.Title, MenuLook.SmallSize);
                    header.alignment = TextAlignmentOptions.MidlineLeft;
                    _headers.Add(header);
                }
            }
        }

        private void Reload(bool rebind)
        {
            _rows = Env.Binding.Rows(Def.Bind);
            _rowsVersion = _rows != null ? _rows.Version : -1;
            Rect v = Viewport;
            int columns = _kind == WidgetKind.Grid ? Mathf.Max(1, (int)(v.width / GridCell)) : 1;
            _list.SetContent(_rows != null ? _rows.Count : 0, RowHeight, v.height, columns);
            if (_focus >= _list.ItemCount)
            {
                _focus = _list.ItemCount - 1;
            }

            _list.Layout(rebind);
        }

        private void BindRow(RowSlot slot, int item, float top, int column)
        {
            Rect v = Viewport;
            float width = v.width / _list.Columns;
            slot.Rect = new Rect(column * width, top, width, RowHeight);
            slot.Show(Env, _viewport, ColumnCount);
            if (_kind == WidgetKind.Table)
            {
                float w = v.width / Mathf.Max(1, ColumnCount);
                for (int c = 0; c < ColumnCount; c++)
                {
                    slot.Set(c, _rows.Cell(item, Def.Columns[c]), new Rect((c * w) + 4f, top, w - 8f, RowHeight), TextAlignmentOptions.MidlineLeft);
                    slot.Fit(c); // a long name would run over the next column
                }
            }
            else
            {
                string text = Def.RowTemplate?.Label != null ? RowText.Substitute(Def.RowTemplate.Label, _rows, item) : _rows.Cell(item, "name");
                slot.Set(0, text, new Rect(slot.Rect.x + 4f, top, width - 8f, RowHeight),
                    _kind == WidgetKind.Grid ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft);
            }
        }

        private void Activate(int item)
        {
            string action = Def.RowTemplate?.Action ?? Def.Action;
            if (action != null)
            {
                Env.Run(RowText.Substitute(action, _rows, item), Def.RowTemplate?.Confirm ?? Def.Confirm);
            }
        }

        /// <summary>One visible row (or grid cell): its labels, parked with it.</summary>
        public sealed class RowSlot
        {
            private readonly List<TextMeshProUGUI> _cells = new List<TextMeshProUGUI>(4);
            private float _size;

            /// <summary>Where it is in the viewport (y from the viewport's top, scrolled).</summary>
            public Rect Rect { get; set; }

            /// <summary>Cell <paramref name="i"/>'s label, or null.</summary>
            public TextMeshProUGUI Cell(int i) => i < _cells.Count ? _cells[i] : null;

            internal void Show(WidgetEnv env, RectTransform viewport, int cells)
            {
                while (_cells.Count < cells)
                {
                    TextMeshProUGUI label = env.Texts.Get(viewport);
                    _size = env.Dark ? MenuLook.SmallSize + 4f : MenuLook.SmallSize;
                    env.Look.Style(label, MenuTextRole.Plain, _size);
                    _cells.Add(label);
                }

                foreach (TextMeshProUGUI c in _cells)
                {
                    c.gameObject.SetActive(true);
                }
            }

            internal void Set(int i, string text, Rect r, TextAlignmentOptions align)
            {
                TextMeshProUGUI label = _cells[i];
                label.alignment = align;
                if (!string.Equals(label.text, text, StringComparison.Ordinal))
                {
                    label.text = text ?? string.Empty;
                }

                TextPool.Place(label, r);
            }

            internal void Fit(int i)
            {
                _cells[i].fontSize = _size;
                TextPool.FitWidth(_cells[i], 0.7f);
            }

            internal void Hide()
            {
                foreach (TextMeshProUGUI c in _cells)
                {
                    c.gameObject.SetActive(false);
                }
            }

            internal void Release(TextPool pool)
            {
                foreach (TextMeshProUGUI c in _cells)
                {
                    pool.Return(c);
                }

                _cells.Clear();
            }
        }
    }
}
