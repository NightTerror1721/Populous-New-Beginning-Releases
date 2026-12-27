using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A detail sheet over an <see cref="IMenuDetail"/> binding (plan F17.3, the Load / Save mock-up's right side): on the
    /// left a square picture with its toggles and caption, and a graph under it; on the right the title, the widget's own
    /// children (the Save screen's name and note fields), the note, badges, facts, rule chips and a status box; across the
    /// bottom a table (tribes) whose <c>tribe</c> column has a colour swatch and whose <c>portrait</c> column a picture.
    /// It takes the height its column gives it (it gives up to <see cref="MinHeight"/>).
    /// </summary>
    public sealed class DetailView : WidgetView
    {
        private const float Gap = 18f;
        private const float MaxPicture = 460f;
        private const float GraphMin = 90f;
        private const float GraphMax = 170f;
        private const float FactRow = 24f;
        private const float FactKey = 150f;
        private const float ChipHeight = 22f;
        private const float RuleHeight = 28f;
        private const float TableHead = 26f;
        private const float TableRow = 34f;

        private static readonly Color32 Frame = new Color32(6, 16, 26, 255);
        private static readonly Color32 OkFill = new Color32(0x3b, 0x6b, 0x2a, 110);
        private static readonly Color32 OkLine = new Color32(0x8f, 0xd1, 0x6a, 200);
        private static readonly Color32 BadFill = new Color32(0x7a, 0x1c, 0x12, 120);
        private static readonly Color32 BadLine = new Color32(0xff, 0x6b, 0x5a, 220);
        private static readonly Color Dim = new Color(0.78f, 0.72f, 0.6f, 1f);

        private readonly List<WidgetView> _children = new List<WidgetView>();
        private readonly List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();
        private readonly List<Fill> _fills = new List<Fill>();
        private readonly List<Fill> _over = new List<Fill>();
        private readonly List<(MenuImage Image, Rect Rect)> _portraits = new List<(MenuImage, Rect)>();
        private readonly List<(string Sprite, Rect Rect)> _icons = new List<(string, Rect)>();
        private readonly List<Rect> _kindRects = new List<Rect>();
        private RectTransform _parent;
        private RawImage _picture;
        private RawImage _graph;
        private MenuGraphic _overlay;
        private int _used;
        private int _version = -1;
        private Rect _pictureBox;
        private Rect _graphBox;
        private WidgetView _held;
        private int _focus = -1;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Detail;

        /// <inheritdoc/>
        public override bool Focusable => Enabled && (Next(-1, 1) >= 0 || Kinds > 1);

        /// <inheritdoc/>
        public override float MinHeight => 420f;

        /// <summary>The picture's frame (tests).</summary>
        public Rect PictureBox => _pictureBox;

        /// <summary>The hosted children (the Save screen's fields).</summary>
        public IReadOnlyList<WidgetView> Children => _children;

        /// <summary>The texts shown now, in layout order (tests).</summary>
        public IEnumerable<string> Texts
        {
            get
            {
                for (int i = 0; i < _used; i++)
                {
                    yield return _labels[i].text;
                }
            }
        }

        private IMenuDetail Detail => Env.Binding.Detail(Def.Bind);

        private int Kinds => Detail?.PictureKindCount ?? 0;

        /// <inheritdoc/>
        public override float Measure(float width) => 2000f; // as tall as the column: it gives up the rest (MinHeight)

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (WidgetView c in _children)
            {
                Env.Factory.Release(c);
            }

            _children.Clear();
            foreach (TextMeshProUGUI l in _labels)
            {
                Env.Texts.Return(l);
            }

            _labels.Clear();
            if (_picture != null)
            {
                ScreenView.Drop(_picture.gameObject);
                ScreenView.Drop(_graph.gameObject);
                ScreenView.Drop(_overlay.gameObject);
                _picture = _graph = null;
                _overlay = null;
            }

            _fills.Clear();
            _over.Clear();
            _portraits.Clear();
            _icons.Clear();
            _kindRects.Clear();
            _used = 0;
            _version = -1;
            _held = null;
            _focus = -1;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Layout();
        }

        /// <inheritdoc/>
        public override bool Tick(float seconds)
        {
            bool changed = false;
            foreach (WidgetView c in _children)
            {
                changed |= c.Tick(seconds);
            }

            IMenuDetail d = Detail;
            return changed || (d != null && d.Version != _version);
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            IMenuDetail d = Detail;
            if (d != null && d.Version != _version)
            {
                Layout();
            }

            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Enabled = Enabled && Env.Actions.Holds(_children[i].Def.EnabledIf);
                _children[i].Refresh(focused && i == _focus);
            }
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            foreach (Fill f in _fills)
            {
                if (f.Line)
                {
                    ScrollViewWidget.Outline(g, f.Rect, f.Colour, f.Width);
                }
                else
                {
                    g.Fill(f.Rect, f.Colour);
                }
            }

            foreach ((string sprite, Rect r) in _icons)
            {
                if (g.Has(sprite))
                {
                    g.Sprite(sprite, r, new Color32(255, 255, 255, 255));
                }
            }

            foreach ((MenuImage image, Rect r) in _portraits)
            {
                SelectorView.DrawImage(g, image, r, 255);
            }

            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Draw(g, focused && i == _focus);
            }

            // Over the picture (its own graphic, drawn after the picture): the toggles and the caption's band.
            _overlay.Clear();
            foreach (Fill f in _over)
            {
                if (f.Line)
                {
                    ScrollViewWidget.Outline(_overlay, f.Rect, f.Colour, f.Width);
                }
                else
                {
                    _overlay.Fill(f.Rect, f.Colour);
                }
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            for (int i = 0; i < _kindRects.Count; i++)
            {
                if (_kindRects[i].Contains(at))
                {
                    IMenuDetail d = Detail;
                    if (d != null)
                    {
                        d.PictureKind = i;
                    }

                    return true;
                }
            }

            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].Rect.Contains(at))
                {
                    if (_children[i].Focusable)
                    {
                        _focus = i;
                    }

                    if (_children[i].Press(at))
                    {
                        _held = _children[i];
                    }

                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at) => _held?.Drag(at);

        /// <inheritdoc/>
        public override void Release()
        {
            _held?.Release();
            _held = null;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_focus >= 0 && _focus < _children.Count && _children[_focus].Key(key))
            {
                return true;
            }

            if (key == MenuKey.Up || key == MenuKey.Down)
            {
                int next = Next(_focus, key == MenuKey.Down ? 1 : -1);
                if (next >= 0)
                {
                    _focus = next;
                    return true;
                }
            }

            // Left / Right switch the picture (minimap / screenshot) when no field took them.
            IMenuDetail d = Detail;
            if (d != null && d.PictureKindCount > 1 && (key == MenuKey.Left || key == MenuKey.Right))
            {
                d.PictureKind = (d.PictureKind + (key == MenuKey.Right ? 1 : d.PictureKindCount - 1)) % d.PictureKindCount;
                return true;
            }

            return false;
        }

        /// <inheritdoc/>
        public override bool Holds(WidgetView view)
        {
            if (view == this)
            {
                return true;
            }

            foreach (WidgetView c in _children)
            {
                if (c.Holds(view))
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
            _picture = ScreenView.NewRect("Detail picture", parent).gameObject.AddComponent<RawImage>();
            _picture.raycastTarget = false;
            _graph = ScreenView.NewRect("Detail graph", parent).gameObject.AddComponent<RawImage>();
            _graph.raycastTarget = false;
            _overlay = ScreenView.NewRect("Detail overlay", parent).gameObject.AddComponent<MenuGraphic>();
            _overlay.raycastTarget = false;
            _overlay.Use(Env.Look.Atlas);
            if (Def.Children != null)
            {
                foreach (WidgetDef d in Def.Children)
                {
                    if (Env.Actions.Holds(d.VisibleIf))
                    {
                        _children.Add(Env.Factory.Create(d, Env, parent));
                    }
                }
            }
        }

        private int Next(int from, int step)
        {
            for (int i = from + step; i >= 0 && i < _children.Count; i += step)
            {
                if (_children[i].Focusable)
                {
                    return i;
                }
            }

            return -1;
        }

        // Everything's place: labels from the pool (the unused ones hidden), fills, the picture and graph.
        private void Layout()
        {
            _used = 0;
            _fills.Clear();
            _over.Clear();
            _portraits.Clear();
            _icons.Clear();
            _kindRects.Clear();
            IMenuDetail d = Detail;
            _version = d?.Version ?? -1;
            Rect r = Rect;
            _overlay.rectTransform.sizeDelta = new Vector2(r.xMax, r.yMax); // its commands are in the parent's frame
            if (d == null || d.Empty)
            {
                _picture.enabled = _graph.enabled = false;
                _pictureBox = _graphBox = default;
                if (d != null)
                {
                    Text(d.EmptyText, new Rect(r.x, r.y + (r.height * 0.4f), r.width, 40f), MenuTextRole.Ink, MenuLook.ItemSize, TextAlignmentOptions.Center);
                }

                PlaceChildren(r.x + (r.width * 0.5f) - 220f, r.y + 20f, 440f);
                HideRest();
                return;
            }

            // The table across the bottom: a heading row and a row per item (at least two rows of room).
            string[] columns = Def.Columns ?? Array.Empty<string>();
            float table = columns.Length > 0 ? TableHead + (Mathf.Max(2, d.RowCount) * TableRow) + 4f : 0f;
            float tableGap = table > 0f ? Gap : 0f;
            float top = r.height - table - tableGap;

            // Left: the square picture (at most MaxPicture, leaving the graph its least room), the graph under it.
            float side = Mathf.Floor(Mathf.Min(MaxPicture, r.width * 0.46f, top - GraphMin - 26f));
            side = Mathf.Max(120f, side);
            _pictureBox = new Rect(r.x, r.y, side, side);
            LayoutPicture(d);
            float gy = _pictureBox.yMax + 10f;
            Text(d.GraphLabel, new Rect(r.x, gy, side, 20f), MenuTextRole.Ink, MenuLook.SmallSize, TextAlignmentOptions.MidlineLeft, true);
            float gh = Mathf.Clamp(top - (gy + 22f) - 4f, 0f, GraphMax);
            _graphBox = new Rect(r.x, gy + 22f, side, gh);
            Texture graph = d.Graph;
            _graph.enabled = graph != null && gh > 8f;
            if (_graph.enabled)
            {
                _graph.texture = graph;
                Place(_graph, new Rect(_graphBox.x + 1f, _graphBox.y + 1f, _graphBox.width - 2f, _graphBox.height - 2f));
                Line(_graphBox, ScrollViewWidget.PaneLine, 1f);
            }

            // Right: title, the hosted fields, note, badges, facts, rules, status.
            float x = r.x + side + Gap, w = r.xMax - x;
            float y = r.y;
            TextMeshProUGUI title = Text(d.Title, new Rect(x, y, w, 38f), MenuTextRole.Title, MenuLook.TitleSize + 4f, TextAlignmentOptions.MidlineLeft);
            title.overflowMode = TextOverflowModes.Ellipsis;
            y += 42f;
            y = PlaceChildren(x, y, Mathf.Min(w, 560f));
            if (!string.IsNullOrEmpty(d.Note))
            {
                TextMeshProUGUI note = Text(d.Note, new Rect(x, y, w, 44f), MenuTextRole.Ink, MenuLook.SmallSize + 2f, TextAlignmentOptions.TopLeft, true);
                note.fontStyle = FontStyles.Italic;
                note.textWrappingMode = TextWrappingModes.Normal;
                note.overflowMode = TextOverflowModes.Ellipsis;
                float used = Mathf.Min(44f, note.GetPreferredValues(d.Note, w, 0f).y);
                y += used + 6f;
            }

            if (d.BadgeCount > 0)
            {
                float bx = x;
                for (int i = 0; i < d.BadgeCount; i++)
                {
                    bx += Chip(d.Badge(i), null, bx, y, ChipHeight, MenuLook.SmallSize - 1f) + 6f;
                }

                y += ChipHeight + 10f;
            }

            for (int i = 0; i < d.FactCount; i++)
            {
                Text(d.FactKey(i), new Rect(x, y, FactKey - 8f, FactRow), MenuTextRole.Ink, MenuLook.SmallSize + 1f, TextAlignmentOptions.MidlineLeft, true);
                TextMeshProUGUI value = Text(d.FactValue(i), new Rect(x + FactKey, y, w - FactKey, FactRow), MenuTextRole.Ink, MenuLook.SmallSize + 1f, TextAlignmentOptions.MidlineLeft);
                value.overflowMode = TextOverflowModes.Ellipsis;
                y += FactRow;
            }

            if (d.RuleCount > 0)
            {
                y += 10f;
                float rx = x;
                for (int i = 0; i < d.RuleCount; i++)
                {
                    string icon = d.RuleIcon(i);
                    float cw = ChipWidth(d.Rule(i).Text, icon, MenuLook.SmallSize + 1f);
                    if (rx > x && rx + cw > x + w)
                    {
                        rx = x;
                        y += RuleHeight + 6f;
                    }

                    rx += Chip(d.Rule(i), icon, rx, y, RuleHeight, MenuLook.SmallSize + 1f) + 6f;
                }

                y += RuleHeight + 10f;
            }

            if (!string.IsNullOrEmpty(d.Status))
            {
                y += 4f;
                var box = new Rect(x, y, w, 40f);
                Add(box, d.StatusOk ? OkFill : BadFill);
                Line(box, d.StatusOk ? OkLine : BadLine, 1f);
                TextMeshProUGUI status = Text((d.StatusOk ? string.Empty : "! ") + d.Status, new Rect(x + 12f, y, w - 24f, 40f), MenuTextRole.Ink, MenuLook.SmallSize + 1f, TextAlignmentOptions.MidlineLeft);
                status.overflowMode = TextOverflowModes.Ellipsis;
            }

            if (table > 0f)
            {
                LayoutTable(d, columns, new Rect(r.x, r.yMax - table, r.width, table));
            }

            HideRest();
        }

        private void LayoutPicture(IMenuDetail d)
        {
            Rect box = _pictureBox;
            Add(box, Frame);
            Line(box, ScrollViewWidget.PaneLine, 2f);
            Texture t = d.Picture;
            _picture.enabled = t != null;
            if (t != null)
            {
                // As large as fits, aspect kept (a 16:9 screenshot has bars above and below).
                float k = Mathf.Min((box.width - 4f) / Mathf.Max(1, t.width), (box.height - 4f) / Mathf.Max(1, t.height));
                float pw = Mathf.Round(t.width * k), ph = Mathf.Round(t.height * k);
                _picture.texture = t;
                Place(_picture, new Rect(Mathf.Round(box.center.x - (pw * 0.5f)), Mathf.Round(box.center.y - (ph * 0.5f)), pw, ph));
            }

            if (d.PictureKindCount > 1)
            {
                float kx = box.x + 8f;
                for (int i = 0; i < d.PictureKindCount; i++)
                {
                    string label = d.PictureKindLabel(i);
                    bool on = i == d.PictureKind;
                    float cw = ChipWidth(label, null, MenuLook.SmallSize);
                    var chip = new Rect(kx, box.y + 8f, cw, 26f);
                    _over.Add(new Fill(chip, on ? new Color32(0x9a, 0x6b, 0x1f, 245) : new Color32(0x2a, 0x1c, 0x0c, 230)));
                    _over.Add(new Fill(chip, on ? CardListView.Gold : ScrollViewWidget.PaneLine, 1f));
                    Text(label, chip, on ? MenuTextRole.Highlight : MenuTextRole.Ink, MenuLook.SmallSize, TextAlignmentOptions.Center);
                    _kindRects.Add(chip);
                    kx += cw + 6f;
                }
            }

            if (!string.IsNullOrEmpty(d.PictureCaption))
            {
                var band = new Rect(box.x + 2f, box.yMax - 24f, box.width - 4f, 22f);
                _over.Add(new Fill(band, new Color32(0, 0, 0, 150)));
                Text(d.PictureCaption, new Rect(band.x + 6f, band.y, band.width - 12f, band.height), MenuTextRole.Ink, MenuLook.SmallSize - 2f, TextAlignmentOptions.MidlineRight, true);
            }
        }

        private void LayoutTable(IMenuDetail d, string[] columns, Rect area)
        {
            float[] share = new float[columns.Length];
            float total = 0f;
            for (int c = 0; c < columns.Length; c++)
            {
                share[c] = columns[c] == "control" ? 2.4f : columns[c] == "tribe" ? 1.6f : 0.8f;
                total += share[c];
            }

            float x = area.x;
            var cols = new Rect[columns.Length];
            for (int c = 0; c < columns.Length; c++)
            {
                float cw = area.width * share[c] / total;
                cols[c] = new Rect(x, area.y, cw, TableHead);
                string key = (Def.Label ?? Def.Bind) + "." + columns[c];
                Text(Env.Look.Has(key) ? Env.Look.Get(key) : columns[c], new Rect(x + 6f, area.y, cw - 12f, TableHead), MenuTextRole.Ink, MenuLook.SmallSize, TextAlignmentOptions.MidlineLeft, true);
                x += cw;
            }

            Add(new Rect(area.x, area.y + TableHead - 1f, area.width, 1f), ScrollViewWidget.PaneLine);
            for (int row = 0; row < d.RowCount; row++)
            {
                float y = area.y + TableHead + (row * TableRow);
                if (row % 2 == 1)
                {
                    Add(new Rect(area.x, y, area.width, TableRow), new Color32(255, 255, 255, 10));
                }

                for (int c = 0; c < columns.Length; c++)
                {
                    Rect cell = new Rect(cols[c].x + 6f, y, cols[c].width - 12f, TableRow);
                    if (columns[c] == "portrait")
                    {
                        MenuImage? portrait = d.RowPortrait(row);
                        if (portrait.HasValue)
                        {
                            _portraits.Add((portrait.Value, new Rect(cell.x, y + 2f, TableRow - 4f, TableRow - 4f)));
                        }

                        continue;
                    }

                    float tx = cell.x;
                    if (c == 0)
                    {
                        uint rgb = d.RowColour(row);
                        var swatch = new Rect(cell.x, y + ((TableRow - 14f) * 0.5f), 14f, 14f);
                        Add(swatch, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                        Line(swatch, new Color32(0, 0, 0, 200), 1f);
                        tx += 22f;
                    }

                    TextMeshProUGUI t = Text(d.Cell(row, columns[c]), new Rect(tx, y, cell.xMax - tx, TableRow), MenuTextRole.Ink, MenuLook.SmallSize + 2f, TextAlignmentOptions.MidlineLeft);
                    t.overflowMode = TextOverflowModes.Ellipsis;
                }
            }
        }

        // The hosted fields, one under the other from (x, y); returns the y under them.
        private float PlaceChildren(float x, float y, float width)
        {
            foreach (WidgetView c in _children)
            {
                float h = c.Measure(width);
                c.Place(new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), h));
                y += h + 6f;
            }

            return _children.Count > 0 ? y + 4f : y;
        }

        private float ChipWidth(string text, string icon, float size)
        {
            TextMeshProUGUI probe = Next();
            Env.Look.Style(probe, MenuTextRole.Ink, size);
            float iconRoom = icon != null ? 24f : 0f;
            float w = Mathf.Ceil(probe.GetPreferredValues(text ?? string.Empty).x) + 16f + iconRoom;
            _used--; // only measured
            return w;
        }

        // A chip at (x, y): fill and line in its colour, its icon, its text; returns its width.
        private float Chip(MenuTag tag, string icon, float x, float y, float height, float size)
        {
            float w = ChipWidth(tag.Text, icon, size);
            var r = new Rect(x, y, w, height);
            var c = new Color32((byte)(tag.Rgb >> 16), (byte)(tag.Rgb >> 8), (byte)tag.Rgb, 255);
            Add(r, new Color32(c.r, c.g, c.b, 50));
            Line(r, new Color32(c.r, c.g, c.b, 210), 1f);
            float tx = x + 8f;
            if (icon != null)
            {
                _icons.Add((icon, new Rect(x + 4f, y + ((height - 20f) * 0.5f), 20f, 20f)));
                tx += 22f;
            }

            Text(tag.Text, new Rect(tx, y, w - (tx - x) - 6f, height), MenuTextRole.Ink, size, TextAlignmentOptions.MidlineLeft);
            return w;
        }

        private TextMeshProUGUI Text(string text, Rect r, MenuTextRole role, float size, TextAlignmentOptions align, bool dim = false)
        {
            TextMeshProUGUI label = Next();
            Env.Look.Style(label, role, size);
            label.alignment = align;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            if (dim)
            {
                label.color = Dim;
            }

            SetText(label, text ?? string.Empty);
            TextPool.Place(label, r);
            return label;
        }

        private TextMeshProUGUI Next()
        {
            if (_used == _labels.Count)
            {
                _labels.Add(Env.Texts.Get(_parent));
            }

            TextMeshProUGUI label = _labels[_used++];
            if (!label.gameObject.activeSelf)
            {
                label.gameObject.SetActive(true);
            }

            return label;
        }

        private void HideRest()
        {
            for (int i = _used; i < _labels.Count; i++)
            {
                if (_labels[i].gameObject.activeSelf)
                {
                    _labels[i].gameObject.SetActive(false);
                }
            }
        }

        private void Add(Rect r, Color32 c) => _fills.Add(new Fill(r, c));

        private void Line(Rect r, Color32 c, float width) => _fills.Add(new Fill(r, c, width));

        private static void Place(RawImage image, Rect r)
        {
            image.rectTransform.anchoredPosition = new Vector2(r.x, -r.y);
            image.rectTransform.sizeDelta = r.size;
        }

        private readonly struct Fill
        {
            public Fill(Rect rect, Color32 colour)
            {
                Rect = rect;
                Colour = colour;
                Width = 0f;
                Line = false;
            }

            public Fill(Rect rect, Color32 colour, float width)
            {
                Rect = rect;
                Colour = colour;
                Width = width;
                Line = true;
            }

            public Rect Rect { get; }

            public Color32 Colour { get; }

            public float Width { get; }

            public bool Line { get; }
        }
    }
}
