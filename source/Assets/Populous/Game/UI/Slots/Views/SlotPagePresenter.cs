using System;
using Populous.Core.Identity;
using Populous.Data.Ui;
using Populous.UI.Hud;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Slots.Views
{
    /// <summary>
    /// One page of the side panel (plan F13.3–F13.4): asks its <see cref="ISlotSource"/> for slot models when the source's
    /// stamp, the pointer, the page or the scale changed, lays them out with <see cref="SlotGrid"/> (or as a table for an
    /// <see cref="ISlotTable"/>) and draws them in one <see cref="SlotPageGraphic"/>; counts are pooled TMP labels. Presses go
    /// back to the source (<see cref="ISlotSource.Press"/>), which hands them to the game through <see cref="ISlotActions"/>.
    /// Pages: only the pages up to the last one with something to show count; while there is more than one the panel grows by
    /// the pager strip (▲, n/m, ▼ at the page's right) and the wheel turns pages too. A shared slot with 2+ active items shows
    /// a small badge with how many; the middle button rotates among them (Q17). No allocation per frame.
    /// </summary>
    public sealed class SlotPagePresenter : IHudPresenter
    {
        /// <summary>Gap between the page frame's top and the first row (the original's 8 px).</summary>
        public const int PageMargin = 8;

        /// <summary>A count's top above a cell's bottom (in the original: bottom − 10).</summary>
        private const int CountRise = 10;

        /// <summary>A table's first row sits 6 px under the page frame's top, 2 above the slot pages' margin.</summary>
        private const int TableShift = 6 - PageMargin;

        /// <summary>Extra gap above a table's vehicle rows (rows at 6, 47, 88, 129, then 190).</summary>
        public const int VehicleRowGap = 20;

        private readonly HudPageLayout _page;
        private readonly ISlotSource _source;
        private readonly ISlotActions _actions;
        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly SlotPageInput _input;
        private readonly RectInt[] _rects = new RectInt[SlotPageGraphic.MaxSlots];
        private readonly int[] _keys = new int[SlotPageGraphic.MaxSlots];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[SlotPageGraphic.MaxSlots];
        private SlotModel[] _models = new SlotModel[32];
        private string[] _litIcons = Array.Empty<string>();
        private Common.SmoothedValue[] _glides = new Common.SmoothedValue[32];
        private int[] _barShown = new int[32];
        private int[] _barRate = new int[32];
        private long _seenGiven = -1;
        private double _lastGlide = double.NegativeInfinity;
        private HudContext _context;
        private SlotGrid _grid;
        private readonly int _top;
        private readonly int _panelWidth;
        private readonly int _pagerWidth;
        private int _visiblePages = 1;

        /// <summary>Hit key of the pager strip's up button.</summary>
        public const int PagerUpKey = -10;

        /// <summary>Hit key of the pager strip's down button.</summary>
        public const int PagerDownKey = -11;

        /// <summary>Height of a pager strip button.</summary>
        public const int PagerButtonHeight = 14;
        private int _placed;
        private int _labelsUsed;
        private long _seenStamp = -1;
        private int _seenScale = -1;
        private int _seenHover = -2;
        private int _seenHeld = -2;
        private int _seenPage = -1;
        private int _seenCount = -1;
        private bool _visible = true;

        /// <summary>A page drawn under <paramref name="layer"/> (the slots canvas), <paramref name="top"/> virtual pixels down.</summary>
        public SlotPagePresenter(RectTransform layer, HudPageLayout page, ISlotSource source, ISlotActions actions, int top,
            int panelWidth = (int)HudScaler.DefaultPanelWidth, int pagerWidth = 12)
        {
            _panelWidth = panelWidth;
            _pagerWidth = pagerWidth;
            _page = page ?? throw new ArgumentNullException(nameof(page));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _actions = actions;
            var go = new GameObject("Page " + page.Id, typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = new Vector2(0f, 1f);
            _rect.anchorMax = new Vector2(0f, 1f);
            _rect.pivot = new Vector2(0f, 1f);
            _rect.anchoredPosition = new Vector2(0f, -(top + PageMargin));
            _top = top + PageMargin;
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = true;
            _input = go.AddComponent<SlotPageInput>();
            (source as ISlotTable)?.BindRows(page.RowNames);
            (source as ISlotArrangeable)?.BindSlots(page.Slots);
        }

        /// <summary>The page layout.</summary>
        public HudPageLayout Page => _page;

        /// <summary>The page's source.</summary>
        public ISlotSource Source => _source;

        /// <summary>The graphic (tests).</summary>
        public SlotPageGraphic Graphic => _graphic;

        /// <summary>The sub-page shown (0 … <see cref="PageCount"/> − 1).</summary>
        public int Current { get; private set; }

        /// <summary>Sub-pages the player can turn to: up to the last one with something to show (at least 1).</summary>
        public int PageCount => _visiblePages;

        /// <summary>Whether the pager strip shows (more than one page to show).</summary>
        public bool NeedsPager => _visiblePages > 1;

        /// <summary>The hovered slot's tooltip, or default.</summary>
        public TextKey HoveredTooltip { get; private set; }

        /// <summary>The hovered slot's key, or -1.</summary>
        public int HoveredKey { get; private set; } = -1;

        /// <summary>Shows or hides the page (tabs).</summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                if (_visible == value)
                {
                    return;
                }

                _visible = value;
                _rect.gameObject.SetActive(value);
                _seenStamp = -1;
                _lastGlide = double.NegativeInfinity; // back in sight: the bars show their state at once, not a catch-up glide
            }
        }

        /// <summary>Turns to sub-page <paramref name="page"/> (clamped).</summary>
        public void ShowPage(int page) => Current = Math.Max(0, Math.Min(page, Math.Max(0, _grid.Pages - 1)));

        // Pages up to the last with an item the player can see (on, "?", or a follower type with people): the pager rule.
        private int VisiblePages(ISlotTable table, int count)
        {
            if (_grid.Pages <= 1)
            {
                return 1;
            }

            int last = 0;
            int types = table != null ? Math.Max(1, table.ColumnCount(_context)) : 0;
            for (int i = 0; i < count; i++)
            {
                ref SlotModel m = ref _models[i];
                bool seen = m.State == SlotState.On || m.State == SlotState.Discoverable || m.State == SlotState.Selected || !m.Faded;
                if (seen)
                {
                    int page = table != null ? (i % types) / _grid.PerPage : i / _grid.PerPage;
                    last = Math.Max(last, page);
                }
            }

            return Math.Min(_grid.Pages, last + 1);
        }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _input.Keys = context?.Keys;
            _graphic.SetAtlas(context?.Atlas);
            _graphic.SetBarColour(HudTribeColours.Ui(context?.Tribes, context?.World != null ? context.World.LocalTribe : TribeId.FromRaw(1)));
            for (int i = 0; i < _glides.Length; i++)
            {
                _glides[i].Reset(); // another match or tribe: shown at once, not glided from the last one
            }

            _seenStamp = -1;
            _seenCount = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_context == null || !_visible)
            {
                return;
            }

            HandleInput();
            int count = _source.Capacity(_context);
            HudScaler scale = _context.Scale;
            int width = _panelWidth;
            ISlotTable table = _source as ISlotTable;
            int items = table != null ? table.ColumnCount(_context) : count;
            if (count != _seenCount || (scale != null && scale.Version != _seenScale))
            {
                _grid = new SlotGrid(_page, items, width);
                Current = Math.Min(Current, _grid.Pages - 1);
                float vehicleGap = table != null ? VehicleRowGap : 0;
                _rect.sizeDelta = new Vector2(width + _pagerWidth, (_page.Rows * (_page.CellHeight + _page.GapY)) - _page.GapY + vehicleGap);
            }

            int hover = _input.Inside ? HitTest(_input.Point) : -1;
            int held = _input.Held ? hover : -1;
            long stamp = _context.World != null ? _context.World.Version(_source.Stamp) : 0;
            if (stamp == _seenStamp && count == _seenCount && hover == _seenHover && held == _seenHeld && Current == _seenPage
                && (scale == null || scale.Version == _seenScale))
            {
                // Nothing new from the source: redraw only while a charge bar is still gliding.
                if (Glide(count, realTime))
                {
                    Layout(table, count);
                }

                return;
            }

            _seenStamp = stamp;
            _seenCount = count;
            _seenHover = hover;
            _seenHeld = held;
            _seenPage = Current;
            _seenScale = scale != null ? scale.Version : 0;
            if (_models.Length < count)
            {
                Array.Resize(ref _models, Math.Max(count, _models.Length * 2));
                Array.Resize(ref _glides, _models.Length);
                Array.Resize(ref _barShown, _models.Length);
                Array.Resize(ref _barRate, _models.Length);
            }

            _source.Fill(_context, new SlotPointer(hover, held), new Span<SlotModel>(_models, 0, count));
            _visiblePages = VisiblePages(table, count);
            Current = Math.Min(Current, _visiblePages - 1);
            _seenPage = Current;
            if (scale != null)
            {
                scale.PanelVirtualWidth = _panelWidth + (NeedsPager ? _pagerWidth : 0); // the strip widens the panel (Q5)
            }

            Glide(count, realTime);
            HoveredTooltip = (uint)hover < (uint)count ? _models[hover].Tooltip
                : table != null && hover >= count ? table.RowTooltip(hover - count) : default; // a row's header (HeaderKey)
            HoveredKey = (uint)hover < (uint)count ? hover : -1;
            Layout(table, count);
        }

        // The charge bars glide between the simulation's steps as the IMGUI spell bar did (SmoothedValue: up within the last
        // interval, at once when it drops). Mana given whole (mana.given) and bars back in sight after a while (the page
        // hidden, another page shown, the panel closed) jump to their state at once instead. True when a shown value or rate
        // moved.
        private bool Glide(int count, double realTime)
        {
            long given = _context?.World != null ? _context.World.Version(HudDataKind.ManaGiven) : 0;
            bool jump = given != _seenGiven || realTime - _lastGlide > Common.SmoothedValue.MaxGlideSeconds;
            _seenGiven = given;
            _lastGlide = realTime;
            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                if (!_models[i].Bar)
                {
                    continue;
                }

                if (jump)
                {
                    _glides[i].JumpTo(_models[i].BarValue, realTime);
                }
                else
                {
                    _glides[i].Update(_models[i].BarValue, realTime, _models[i].BarMax);
                }

                int shown = (int)_glides[i].Shown;
                int rate = (int)Math.Min(int.MaxValue, _glides[i].RatePerSecond);
                if (shown != _barShown[i] || rate != _barRate[i])
                {
                    _barShown[i] = shown;
                    _barRate[i] = rate;
                    moved = true;
                }
            }

            return moved;
        }

        /// <summary>
        /// Centre of item <paramref name="item"/>'s cell in virtual pixels from the panel's top-left, turning to its page; false
        /// before the page is laid out or for an item it has not.
        /// </summary>
        public bool TryItemCentre(int item, out Vector2Int centre)
        {
            centre = default;
            if (_grid.PerPage <= 0 || item < 0 || item >= _grid.Count)
            {
                return false;
            }

            int page = item / _grid.PerPage;
            if (!_grid.Place(page, item - _grid.FirstOf(page), out int x, out int y))
            {
                return false;
            }

            if (page != Current)
            {
                ShowPage(page);
            }

            centre = new Vector2Int(x + (_page.CellWidth / 2), _top + y + (_page.CellHeight / 2));
            return true;
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _graphic.Begin();
            _graphic.Commit(true);
            HideLabels(0);
        }

        private void Layout(ISlotTable table, int count)
        {
            _graphic.Begin();
            _placed = 0;
            int labels = 0;
            if (table != null)
            {
                int types = table.ColumnCount(_context);
                int first = _grid.FirstOf(Current);
                int shown = _grid.OnPage(Current);
                for (int row = 0; row < table.RowCount; row++)
                {
                    if (!table.RowShown(_context, row))
                    {
                        continue;
                    }

                    int shift = TableShift + (table.IsVehicleRow(row) ? VehicleRowGap : 0);
                    _grid.Cell(0, row, out int hx, out int hy);
                    hy += shift;

                    // The row header: small frame, the row's icon, the row's total (every type, not only this sub-page's).
                    int sum = 0;
                    for (int t = 0; t < types; t++)
                    {
                        int item = (row * types) + t;
                        if (item < count && _models[item].Count > 0)
                        {
                            sum += _models[item].Count;
                        }
                    }

                    // Pressable (key count + row: every type of the row's bucket); lit and framed as hovered / held.
                    int key = count + row;
                    bool hovered = key == _seenHover, held = key == _seenHeld;
                    string icon = table.RowIcon(row);
                    var header = new SlotModel
                    {
                        State = SlotState.On, Icon = hovered && icon != null ? RowIconLit(row, icon) : icon, IconRise = 4, Count = sum, AltCount = 1,
                    };
                    string frame = held ? HudPieces.SmallFrameHeld : hovered ? HudPieces.SmallFrameHover : HudPieces.SmallFrame;
                    _graphic.AddSlot(in header, frame, hx, hy, _page.CellWidth, _page.CellHeight);
                    if (_placed < _rects.Length)
                    {
                        _rects[_placed] = new RectInt(hx, hy, _page.CellWidth, _page.CellHeight);
                        _keys[_placed++] = key;
                    }

                    CountLabel(sum, hx, hy, ref labels);
                    for (int c = 0; c < shown; c++)
                    {
                        int item = (row * types) + first + c;
                        if (item >= count)
                        {
                            continue;
                        }

                        _grid.Cell(1 + c, row, out int x, out int y);
                        Place(item, x, y + shift, ref labels);
                    }
                }
            }
            else
            {
                int first = _grid.FirstOf(Current);
                int shown = _grid.OnPage(Current);
                for (int s = 0; s < shown; s++)
                {
                    if (_grid.Place(Current, s, out int x, out int y))
                    {
                        Place(first + s, x, y, ref labels);
                    }
                }
            }

            if (NeedsPager)
            {
                Pager(ref labels);
            }

            _graphic.Commit(true);
            HideLabels(labels);
        }

        // The pager strip right of the grid (Q5 a): ▲ at the top, n/m in the middle, ▼ at the bottom; the button under the pointer lit.
        private void Pager(ref int labels)
        {
            int x = _panelWidth;
            int h = (int)_rect.sizeDelta.y;
            var up = new RectInt(x, 0, _pagerWidth, PagerButtonHeight);
            var down = new RectInt(x, h - PagerButtonHeight, _pagerWidth, PagerButtonHeight);
            PagerButton(up, PagerUpKey, true);
            PagerButton(down, PagerDownKey, false);
            if (labels < _labels.Length)
            {
                TextMeshProUGUI label = Label(labels++);
                label.SetText("{0}/{1}", Current + 1, _visiblePages);
                label.rectTransform.anchoredPosition = new Vector2(x, -((h / 2) - 5));
                label.rectTransform.sizeDelta = new Vector2(_pagerWidth, 10f);
            }
        }

        private void PagerButton(RectInt r, int key, bool upwards)
        {
            bool held = key == _seenHeld, hovered = key == _seenHover;
            _graphic.AddFrame(held ? HudPieces.SmallFrameHeld : hovered ? HudPieces.SmallFrameHover : HudPieces.SmallFrame, r);
            // A 7-wide triangle in rows of 1, 3, 5, 7 px, the ink of the shot pips' white (lit while hovered).
            Color32 ink = hovered || held ? new Color32(255, 247, 187, 255) : new Color32(219, 179, 63, 255);
            int press = held ? 1 : 0;
            int cx = r.x + (r.width / 2), top = r.y + ((r.height - 4) / 2) + press;
            for (int row = 0; row < 4; row++)
            {
                int half = upwards ? row : 3 - row;
                _graphic.AddFill(new RectInt(cx - half, top + row, (2 * half) + 1, 1), ink);
            }

            if (_placed < _rects.Length)
            {
                _rects[_placed] = r;
                _keys[_placed++] = key;
            }
        }

        /// <summary>Side of a shared slot's badge (virtual px).</summary>
        public const int BadgeSize = 10;

        // A shared slot's badge: only while 2+ of its items are active, the HUD's small cell frame at half thickness with the
        // number of active items in the counts' font; buildings at the top right, spells right of the icon above the charge
        // bar. The middle button rotates.
        private void SharedBadge(in SlotModel model, int x, int y, ref int labels)
        {
            int n = model.AltCount;
            if (n < 2)
            {
                return;
            }

            bool tall = _page.CellHeight >= 48; // the buildings' 46 × 52 cells
            int inset = tall ? 3 : 1;
            int bx = x + _page.CellWidth - BadgeSize - inset;
            int by = tall ? y + 3 : y + _page.CellHeight - BadgeSize - 9;
            var r = new RectInt(bx, by, BadgeSize, BadgeSize);
            _graphic.AddFill(new RectInt(bx + 1, by + 1, BadgeSize - 2, BadgeSize - 2), new Color32(11, 15, 11, 255));
            _graphic.AddFrame(HudPieces.SmallFrame, r, 255, true);
            if (labels < _labels.Length)
            {
                TextMeshProUGUI label = Label(labels++);
                label.SetText("{0}", n);
                label.rectTransform.anchoredPosition = new Vector2(bx, -(by + 1));
                label.rectTransform.sizeDelta = new Vector2(BadgeSize, BadgeSize - 1);
            }
        }

        private void Place(int item, int x, int y, ref int labels)
        {
            ref SlotModel model = ref _models[item];
            SlotModel drawn = model;
            if (drawn.Bar)
            {
                drawn.BarValue = _barShown[item]; // the glided charge
                drawn.BarRate = _barRate[item];
            }

            _graphic.AddSlot(in drawn, _source.FramePrefix(in model), x, y, _page.CellWidth, _page.CellHeight);
            if (_placed < _rects.Length)
            {
                _rects[_placed] = new RectInt(x, y, _page.CellWidth, _page.CellHeight);
                _keys[_placed++] = item;
            }

            CountLabel(model.Count, x, y, ref labels);
            SharedBadge(in model, x, y, ref labels);
        }

        // A cell's count, centred, its top 10 px above the cell's bottom; none at 0.
        private void CountLabel(int count, int x, int y, ref int labels)
        {
            if (count > 0 && labels < _labels.Length)
            {
                TextMeshProUGUI label = Label(labels++);
                label.SetText("{0}", count);
                label.rectTransform.anchoredPosition = new Vector2(x, -(y + _page.CellHeight - CountRise));
                label.rectTransform.sizeDelta = new Vector2(_page.CellWidth, 10f);
            }
        }

        // "row-x-lit", built once per row.
        private string RowIconLit(int row, string icon)
        {
            if (_litIcons.Length <= row)
            {
                Array.Resize(ref _litIcons, row + 1);
            }

            if (_litIcons[row] == null || !_litIcons[row].StartsWith(icon, StringComparison.Ordinal))
            {
                _litIcons[row] = icon + "-lit";
            }

            return _litIcons[row];
        }

        private int HitTest(Vector2Int point)
        {
            for (int i = 0; i < _placed; i++)
            {
                if (_rects[i].Contains(point))
                {
                    return _keys[i];
                }
            }

            return -1;
        }

        private void HandleInput()
        {
            if (!_input.Take(out Vector2Int point, out SlotAction action, out int wheel))
            {
                return;
            }

            if (wheel != 0 && NeedsPager)
            {
                Current = (Current + wheel + _visiblePages) % _visiblePages;
            }

            if (action != SlotAction.None)
            {
                int key = HitTest(point);
                if ((key == PagerUpKey || key == PagerDownKey) && (action & SlotAction.Primary) != 0 && NeedsPager)
                {
                    // ▲ = the page before (up the strip), ▼ = the next; both wrap like the wheel.
                    Current = (Current + (key == PagerUpKey ? -1 : 1) + _visiblePages) % _visiblePages;
                }
                else if (key >= 0)
                {
                    _source.Press(_context, key, action, _actions);
                    _seenStamp = -1; // the press may change the looks at once (held frame, selection)
                }
            }
        }

        private TextMeshProUGUI Label(int index)
        {
            TextMeshProUGUI label = _labels[index];
            if (label == null)
            {
                var go = new GameObject("Count", typeof(RectTransform));
                go.transform.SetParent(_rect, false);
                label = go.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.alignment = TextAlignmentOptions.Top;
                label.fontSize = 8f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.color = Color.white;
                if (_context?.Theme != null && _context.Theme.Font != null)
                {
                    label.font = _context.Theme.Font;
                }

                RectTransform rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                _labels[index] = label;
            }

            if (!label.gameObject.activeSelf)
            {
                label.gameObject.SetActive(true);
            }

            return label;
        }

        private void HideLabels(int from)
        {
            for (int i = from; i < _labelsUsed; i++)
            {
                if (_labels[i] != null)
                {
                    _labels[i].gameObject.SetActive(false);
                }
            }

            _labelsUsed = from;
        }
    }
}
