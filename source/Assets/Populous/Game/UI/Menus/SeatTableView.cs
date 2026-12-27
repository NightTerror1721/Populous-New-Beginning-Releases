using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A <c>seatTable</c> (plan F19.5.6): one row per seat (<c>rows</c>, 8 by default) built from the row template's children
    /// with <c>{seat}</c> replaced, under their <c>header</c> keys; a numbered chip in the seat's colour (the template's
    /// <c>swatch</c>) leads each row. A row shows while the template's <c>visibleIf</c> holds, a cell while its own does;
    /// a press on a row selects its seat (the table's <c>bind</c>, an integer). Cells sit in the table's frame, so an open
    /// drop list anchors through the column that holds the table.
    /// </summary>
    public sealed class SeatTableView : WidgetView
    {
        /// <summary>Row height, px.</summary>
        public const float RowHeightPx = 38f;

        /// <summary>Header height, px.</summary>
        public const float HeaderPx = 26f;

        /// <summary>The seat chip's column, px.</summary>
        public const float SeatColumn = 44f;

        private const int DefaultRows = 8;

        private readonly List<TextMeshProUGUI> _headers = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _seats = new List<TextMeshProUGUI>();
        private readonly List<WidgetView> _cells = new List<WidgetView>();     // live cells, row-major (null: hidden)
        private readonly List<bool> _mask = new List<bool>();                  // per row: shown, then per cell: shown
        private readonly List<int> _rowOf = new List<int>();                   // shown rows' seats, top to bottom
        private RectTransform _parent;
        private WidgetView _held;
        private string[] _rowIf, _swatchOf;   // per seat (index seat - 1): the template's visibleIf / swatch, {seat} replaced once
        private string[] _cellIf;              // per seat and column: the cell's visibleIf
        private bool _built;
        private float[] _widths;
        private float _builtWidth;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.SeatTable;

        /// <summary>The seats shown, top to bottom.</summary>
        public IReadOnlyList<int> Seats => _rowOf;

        /// <summary>The live cell of seat row <paramref name="row"/> (0-based among shown) and column <paramref name="column"/>, or null.</summary>
        public WidgetView Cell(int row, int column) => _cells[(row * Columns) + column];

        private int RowCount => Def.Rows > 0 ? Def.Rows : DefaultRows;

        private int Columns => Def.RowTemplate?.Children?.Count ?? 0;

        /// <inheritdoc/>
        public override float Measure(float width) => HeaderPx + (CountShown() * RowHeightPx);

        /// <inheritdoc/>
        public override bool SizeChanged
        {
            get
            {
                int i = 0;
                for (int seat = 1; seat <= RowCount; seat++)
                {
                    bool row = RowShown(seat);
                    if (i >= _mask.Count || _mask[i++] != row)
                    {
                        return true;
                    }

                    for (int c = 0; row && c < Columns; c++)
                    {
                        if (i >= _mask.Count || _mask[i++] != CellShown(seat, c))
                        {
                            return true;
                        }
                    }
                }

                return i != _mask.Count;
            }
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            ReleaseCells();
            _rowIf = _swatchOf = _cellIf = null;
            foreach (TextMeshProUGUI t in _headers)
            {
                Env.Texts.Return(t);
            }

            _headers.Clear();
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            if (!_built || !Mathf.Approximately(rect.width, _builtWidth) || SizeChanged)
            {
                Build(); // the cells change only with the shown rows / cells or the width; a scroll just moves them
                _builtWidth = rect.width;
            }

            float[] widths = Widths(rect.width);
            float x = rect.x + SeatColumn;
            for (int c = 0; c < Columns; c++)
            {
                TextPool.Place(_headers[c], new Rect(x + 2f, rect.y, Mathf.Max(0f, widths[c] - 4f), HeaderPx));
                x += widths[c];
            }

            for (int r = 0; r < _rowOf.Count; r++)
            {
                float y = rect.y + HeaderPx + (r * RowHeightPx);
                TextPool.Place(_seats[r], SeatChip(y));
                x = rect.x + SeatColumn;
                for (int c = 0; c < Columns; c++)
                {
                    Cell(r, c)?.Place(new Rect(x + 2f, y + 2f, widths[c] - 4f, RowHeightPx - 4f));
                    x += widths[c];
                }
            }
        }

        // Makes the shown rows' cells (and remembers what was shown, for SizeChanged).
        private void Build()
        {
            ReleaseCells();
            _built = true;
            for (int seat = 1; seat <= RowCount; seat++)
            {
                bool shown = RowShown(seat);
                _mask.Add(shown);
                if (!shown)
                {
                    continue;
                }

                _rowOf.Add(seat);
                TextMeshProUGUI number = Label(_parent, MenuTextRole.Ink, MenuLook.SmallSize + 4f);
                number.alignment = TextAlignmentOptions.Center;
                SetText(number, seat.ToString(CultureInfo.InvariantCulture));
                _seats.Add(number);
                for (int c = 0; c < Columns; c++)
                {
                    bool cell = CellShown(seat, c);
                    _mask.Add(cell);
                    _cells.Add(cell ? Env.Factory.Create(CellDef(seat, c), Env, _parent) : null);
                }
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            for (int i = 0; i < _headers.Count; i++)
            {
                Env.Look.Style(_headers[i], MenuTextRole.Normal, MenuLook.SmallSize);
                SetText(_headers[i], CellShown(1, i) ? TextOf(Def.RowTemplate.Children[i].Header) : string.Empty); // a column hidden for all (procedural only)
            }

            foreach (TextMeshProUGUI t in _seats)
            {
                Env.Look.Style(t, MenuTextRole.Ink, MenuLook.SmallSize + 4f);
            }

            foreach (WidgetView cell in _cells)
            {
                if (cell != null)
                {
                    cell.Enabled = Enabled && Env.Actions.Holds(cell.Def.EnabledIf);
                    cell.Refresh(focused && cell == _held);
                }
            }
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            int selected = Def.Bind != null ? Env.Binding.GetInt(Def.Bind) : 0;
            g.Fill(new Rect(Rect.x, Rect.y + HeaderPx - 2f, Rect.width, 1f), ScrollViewWidget.PaneLine);
            for (int r = 0; r < _rowOf.Count; r++)
            {
                int seat = _rowOf[r];
                float y = Rect.y + HeaderPx + (r * RowHeightPx);
                if (seat == selected)
                {
                    g.Fill(new Rect(Rect.x, y, Rect.width, RowHeightPx), new Color32(0xf0, 0xc3, 0x5a, 34));
                }

                g.Fill(new Rect(Rect.x, y + RowHeightPx - 1f, Rect.width, 1f), new Color32(0x7a, 0x5a, 0x2a, 110));
                Rect chip = SeatChip(y);
                string swatch = Swatch(seat);
                uint? rgb = Env.Binding.SwatchOf(swatch, Env.Binding.GetChoice(swatch));
                g.Fill(chip, rgb.HasValue ? SelectorView.Rgb(rgb.Value) : new Color32(0x8a, 0x70, 0x48, 255));
                ScrollViewWidget.Outline(g, chip, seat == selected ? new Color32(0xf0, 0xc3, 0x5a, 255) : new Color32(0, 0, 0, 160), 2f);
                for (int c = 0; c < Columns; c++)
                {
                    Cell(r, c)?.Draw(g, focused && Cell(r, c) == _held);
                }
            }
        }

        /// <inheritdoc/>
        public override string HintAt(Vector2 at)
        {
            float x = Rect.x + SeatColumn;
            int row = at.y < Rect.y + HeaderPx ? -1 : (int)((at.y - Rect.y - HeaderPx) / RowHeightPx);
            for (int c = 0; c < Columns && _widths != null; c++)
            {
                x += _widths[c];
                if (at.x < x)
                {
                    return row < 0 ? Env.Look.HintOf(Def.RowTemplate.Children[c].Id) : row < _rowOf.Count ? Cell(row, c)?.HintAt(at) : null;
                }
            }

            return null;
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            int r = (int)((at.y - Rect.y - HeaderPx) / RowHeightPx);
            if (at.y < Rect.y + HeaderPx || r < 0 || r >= _rowOf.Count)
            {
                return true;
            }

            if (Def.Bind != null && Enabled)
            {
                Env.Binding.SetInt(Def.Bind, _rowOf[r]); // any press on a row selects its seat
            }

            for (int c = 0; c < Columns; c++)
            {
                WidgetView cell = Cell(r, c);
                if (cell != null && cell.Rect.Contains(at) && cell.Enabled && cell.Press(at))
                {
                    _held = cell;
                    break;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at) => _held?.Drag(at);

        /// <inheritdoc/>
        public override void Release()
        {
            _held?.Release();
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            int at = _held != null ? _cells.IndexOf(_held) : -1;
            int row = at >= 0 ? at / Math.Max(1, Columns) : -1, column = at >= 0 ? at % Math.Max(1, Columns) : -1;
            switch (key)
            {
                case MenuKey.Up:
                case MenuKey.Down:
                    int next = row < 0 ? (key == MenuKey.Down ? 0 : _rowOf.Count - 1) : row + (key == MenuKey.Down ? 1 : -1);
                    if (next < 0 || next >= _rowOf.Count)
                    {
                        _held = null; // past the first / last seat: the pane moves on
                        return false;
                    }

                    return FocusCell(next, Math.Max(0, column), 1);
                case MenuKey.Left:
                case MenuKey.Right:
                    if (row < 0)
                    {
                        return false;
                    }

                    int step = key == MenuKey.Right ? 1 : -1;
                    for (int c = column + step; c >= 0 && c < Columns; c += step)
                    {
                        if (Usable(Cell(row, c)))
                        {
                            _held = Cell(row, c);
                            return true;
                        }
                    }

                    return false; // the row's first / last cell: the screen may move to the next pane
                default:
                    return _held != null && _held.Key(key); // Enter opens a cell's list
            }
        }

        // Keyboard focus on row's first usable cell from column on (else back from it); selects its seat.
        private bool FocusCell(int row, int column, int step)
        {
            if (Def.Bind != null && Enabled)
            {
                Env.Binding.SetInt(Def.Bind, _rowOf[row]);
            }

            for (int n = 0; n < Columns; n++)
            {
                int c = column + (n * step);
                int back = column - n;
                if (c < Columns && Usable(Cell(row, c)))
                {
                    _held = Cell(row, c);
                    return true;
                }

                if (back >= 0 && Usable(Cell(row, back)))
                {
                    _held = Cell(row, back);
                    return true;
                }
            }

            _held = null;
            return true;
        }

        private static bool Usable(WidgetView cell) => cell != null && cell.Focusable && cell.Enabled;

        /// <inheritdoc/>
        public override bool Holds(WidgetView view)
        {
            if (view == this)
            {
                return true;
            }

            foreach (WidgetView cell in _cells)
            {
                if (cell != null && cell.Holds(view))
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _parent = parent;
            for (int c = 0; c < Columns; c++)
            {
                TextMeshProUGUI h = Label(parent, MenuTextRole.Normal, MenuLook.SmallSize);
                h.alignment = TextAlignmentOptions.MidlineLeft;
                _headers.Add(h);
            }
        }

        /// <summary>The cell def of <paramref name="seat"/>, column <paramref name="column"/> (<c>{seat}</c> replaced).</summary>
        public WidgetDef CellDef(int seat, int column) =>
            Def.RowTemplate.Children[column].With("{seat}", seat.ToString(CultureInfo.InvariantCulture));

        /// <summary>The most a 0-width (flexible) column takes; past it, a wide table widens its fixed columns.</summary>
        public const float FlexibleMax = 240f;

        // Column widths: fixed ones, the rest shared by the 0-width ones (up to FlexibleMax each); a table wider than that
        // (ultrawide) grows its fixed columns by up to half, so their values are not cut, and leaves the rest empty.
        private float[] Widths(float width)
        {
            IReadOnlyList<WidgetDef> cols = Def.RowTemplate.Children;
            if (_widths == null || _widths.Length != cols.Count)
            {
                _widths = new float[cols.Count];
            }

            float[] widths = _widths;
            float rest = width - SeatColumn;
            float fixedSum = 0f;
            int flexible = 0;
            for (int c = 0; c < cols.Count; c++)
            {
                widths[c] = cols[c].Width;
                if (!CellShown(1, c))
                {
                    widths[c] = -1f; // hidden for every seat (procedural only): it takes no room
                    continue;
                }

                rest -= widths[c];
                fixedSum += widths[c];
                flexible += cols[c].Width <= 0 ? 1 : 0;
            }

            float share = flexible > 0 ? Mathf.Clamp(rest / flexible, 40f, FlexibleMax) : 0f;
            float spare = rest - (share * flexible);
            float grow = fixedSum > 0f && spare > 0f ? Mathf.Min(1.5f, 1f + (spare / fixedSum)) : 1f;
            for (int c = 0; c < cols.Count; c++)
            {
                widths[c] = widths[c] < 0f ? 0f : widths[c] == 0f ? share : widths[c] * grow;
            }

            return widths;
        }

        private Rect SeatChip(float y) => new Rect(Rect.x + 6f, y + ((RowHeightPx - 28f) * 0.5f), 28f, 28f);

        private string Swatch(int seat)
        {
            Conditions();
            return _swatchOf[seat - 1];
        }

        private bool RowShown(int seat)
        {
            Conditions();
            return Env.Actions.Holds(_rowIf[seat - 1]);
        }

        private bool CellShown(int seat, int column)
        {
            Conditions();
            return Env.Actions.Holds(_cellIf[((seat - 1) * Columns) + column]);
        }

        // The {seat} strings, made once per attach: the per-frame checks then allocate nothing.
        private void Conditions()
        {
            if (_rowIf != null)
            {
                return;
            }

            int rows = RowCount, columns = Columns;
            _rowIf = new string[rows];
            _swatchOf = new string[rows];
            _cellIf = new string[rows * columns];
            for (int seat = 1; seat <= rows; seat++)
            {
                string n = seat.ToString(CultureInfo.InvariantCulture);
                _rowIf[seat - 1] = Def.RowTemplate.VisibleIf?.Replace("{seat}", n);
                _swatchOf[seat - 1] = Def.RowTemplate.Swatch?.Replace("{seat}", n);
                for (int c = 0; c < columns; c++)
                {
                    _cellIf[((seat - 1) * columns) + c] = Def.RowTemplate.Children[c].VisibleIf?.Replace("{seat}", n);
                }
            }
        }

        private int CountShown()
        {
            int n = 0;
            for (int seat = 1; seat <= RowCount; seat++)
            {
                n += RowShown(seat) ? 1 : 0;
            }

            return n;
        }

        private void ReleaseCells()
        {
            foreach (WidgetView cell in _cells)
            {
                Env.Factory.Release(cell);
            }

            foreach (TextMeshProUGUI t in _seats)
            {
                Env.Texts.Return(t);
            }

            _cells.Clear();
            _seats.Clear();
            _mask.Clear();
            _rowOf.Clear();
            _held = null;
            _built = false;
        }
    }
}
