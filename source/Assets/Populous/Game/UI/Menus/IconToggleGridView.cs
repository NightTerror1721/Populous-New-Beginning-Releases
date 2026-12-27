using System.Collections.Generic;
using System.Text;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// An <c>iconToggleGrid</c> (plan F19.5.6): one icon cell per row of its <c>bind</c> rows (spells, buildings), from the
    /// row template with <c>{row.x}</c> replaced: <c>bind</c> the on / off binding, <c>mark</c> an optional second one
    /// (charging, a gold corner), <c>image</c> the atlas icon (<c>-clicked</c>, the white set, added; <c>-available</c> without one), <c>label</c>
    /// its name. A press cycles off, on, marked (or off, on without a mark).
    /// </summary>
    public sealed class IconToggleGridView : WidgetView
    {
        /// <summary>A cell's size, px.</summary>
        public static readonly Vector2 CellSize = new Vector2(104f, 80f); // wide enough for a whole long word of a caption ("Entrenamiento", "Teletransporte")

        /// <summary>Gap between cells, px.</summary>
        public const float Gap = 6f;

        private readonly List<TextMeshProUGUI> _names = new List<TextMeshProUGUI>();
        private readonly StringBuilder _text = new StringBuilder();
        private RectTransform _parent;
        private IMenuRows _rows;
        private int _version = -1;
        private int _placedCount = -1;
        private readonly List<string> _binds = new List<string>(), _marks = new List<string>(), _on = new List<string>(), _off = new List<string>();
        private int _cachedVersion = int.MinValue;
        private int _focus = -1; // the keyboard's cell

        /// <summary>The keyboard's cell, −1 none.</summary>
        public int FocusCell => _focus;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.IconToggleGrid;

        /// <summary>Cells (the rows' count).</summary>
        public int Count => Rows?.Count ?? 0;

        /// <inheritdoc/>
        public override bool SizeChanged => Count != _placedCount;

        private IMenuRows Rows => _rows ?? (_rows = Env.Binding.Rows(Def.Bind));

        /// <inheritdoc/>
        public override float Measure(float width)
        {
            int perRow = PerRow(width);
            int lines = (Count + perRow - 1) / perRow;
            return Mathf.Max(CellSize.y, (lines * (CellSize.y + Gap)) - Gap);
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (TextMeshProUGUI t in _names)
            {
                Env.Texts.Return(t);
            }

            _names.Clear();
            _rows = null;
            _version = -1;
            _placedCount = -1;
            _cachedVersion = int.MinValue;
            _focus = -1;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            _placedCount = Count;
            _version = -1;
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            int count = Count;
            while (_names.Count < count)
            {
                TextMeshProUGUI t = Label(_parent, MenuTextRole.Ink, MenuLook.InkSize);
                t.alignment = TextAlignmentOptions.Bottom;
                t.textWrappingMode = TextWrappingModes.Normal;
                _names.Add(t);
            }

            while (_names.Count > count)
            {
                Env.Texts.Return(_names[_names.Count - 1]);
                _names.RemoveAt(_names.Count - 1);
            }

            for (int i = 0; i < count; i++)
            {
                Env.Look.Style(_names[i], MenuTextRole.Ink, MenuLook.InkSize);
                _names[i].alpha = On(i) ? 1f : 0.45f;
                if (_version != Rows.Version)
                {
                    SetText(_names[i], NameOf(i));
                }

                Rect cell = CellRect(i);
                TextPool.Place(_names[i], new Rect(cell.x + 4f, cell.y + 38f, cell.width - 8f, cell.height - 40f));
            }

            _version = Rows?.Version ?? 0;
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            for (int i = 0; i < Count; i++)
            {
                Rect cell = CellRect(i);
                bool on = On(i);
                g.Fill(cell, on ? new Color32(0x5b, 0x44, 0x26, 235) : new Color32(0x2a, 0x1f, 0x12, 200));
                ScrollViewWidget.Outline(g, cell, on ? new Color32(0xdb, 0xb3, 0x3f, 255) : ScrollViewWidget.PaneLine, 1f);
                Cache();
                if (_on[i] != null)
                {
                    string name = _on[i];
                    if (!g.Has(name))
                    {
                        name = _off[i];
                    }

                    if (g.Has(name))
                    {
                        Vector2 size = g.SizeOf(name);
                        float k = size.y > 0f ? Mathf.Min(32f / size.y, (cell.width - 8f) / Mathf.Max(1f, size.x)) : 1f;
                        var r = new Rect(cell.center.x - (size.x * k * 0.5f), cell.y + 4f, size.x * k, size.y * k);
                        g.Sprite(name, r, new Color32(255, 255, 255, (byte)(on ? 255 : 80)));
                    }
                }

                if (focused && i == _focus)
                {
                    ScrollViewWidget.Outline(g, cell, new Color32(0xff, 0xf7, 0xbb, 255), 2f);
                }

                if (Marked(i))
                {
                    var mark = new Rect(cell.xMax - 14f, cell.y + 3f, 11f, 11f);
                    g.Fill(mark, new Color32(0xf0, 0xc3, 0x5a, 255));
                    ScrollViewWidget.Outline(g, mark, new Color32(0, 0, 0, 200), 1f);
                }
            }
        }

        /// <summary>The cell under <paramref name="at"/>, −1 none.</summary>
        public int CellAt(Vector2 at)
        {
            for (int i = 0; i < Count; i++)
            {
                if (CellRect(i).Contains(at))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            int i = CellAt(at);
            if (i < 0 || !Enabled)
            {
                return true;
            }

            _focus = i;
            Cycle(i);
            return true;
        }

        /// <summary>Arrows move along the cells (out at the grid's edges), Enter cycles the cell as a press.</summary>
        public override bool Key(MenuKey key)
        {
            int count = Count;
            if (count == 0 || !Enabled)
            {
                return false;
            }

            int perRow = PerRow(Rect.width);
            switch (key)
            {
                case MenuKey.Accept:
                    if (_focus < 0 || _focus >= count)
                    {
                        return false;
                    }

                    Cycle(_focus);
                    return true;
                case MenuKey.Up:
                case MenuKey.Down:
                    if (_focus < 0)
                    {
                        _focus = key == MenuKey.Down ? 0 : ((count - 1) / perRow) * perRow;
                        return true;
                    }

                    int next = _focus + (key == MenuKey.Down ? perRow : -perRow);
                    if (next < 0 || next >= count)
                    {
                        _focus = -1;
                        return false;
                    }

                    _focus = next;
                    return true;
                case MenuKey.Left:
                case MenuKey.Right:
                    int side = _focus + (key == MenuKey.Right ? 1 : -1);
                    if (_focus < 0 || side < 0 || side >= count || side / perRow != _focus / perRow)
                    {
                        return false;
                    }

                    _focus = side;
                    return true;
                default:
                    return false;
            }
        }

        // A press's cycle: off → on, on → marked (when it has a mark), else → off.
        private void Cycle(int i)
        {
            Cache();
            string bind = _binds[i], mark = _marks[i];
            bool on = On(i), marked = Marked(i);
            if (!on)
            {
                Env.Binding.SetInt(bind, 1);
            }
            else if (!string.IsNullOrEmpty(mark) && !marked)
            {
                Env.Binding.SetInt(mark, 1);
            }
            else
            {
                if (marked)
                {
                    Env.Binding.SetInt(mark, 0);
                }

                Env.Binding.SetInt(bind, 0);
            }
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent) => _parent = parent;

        /// <summary>Cell <paramref name="i"/>'s rect.</summary>
        public Rect CellRect(int i)
        {
            int perRow = PerRow(Rect.width);
            return new Rect(Rect.x + ((i % perRow) * (CellSize.x + Gap)), Rect.y + ((i / perRow) * (CellSize.y + Gap)), CellSize.x, CellSize.y);
        }

        private bool On(int i)
        {
            Cache();
            return Env.Binding.GetInt(_binds[i]) != 0;
        }

        private bool Marked(int i)
        {
            Cache();
            string mark = _marks[i];
            return !string.IsNullOrEmpty(mark) && Env.Binding.GetInt(mark) != 0;
        }

        // Each row's binding, mark and icon names, made when the rows change (the per-frame reads then allocate nothing).
        private void Cache()
        {
            int version = Rows?.Version ?? 0;
            if (version == _cachedVersion && _binds.Count == Count)
            {
                return;
            }

            _cachedVersion = version;
            _binds.Clear();
            _marks.Clear();
            _on.Clear();
            _off.Clear();
            for (int i = 0; i < Count; i++)
            {
                _binds.Add(Sub(Def.RowTemplate.Bind, i));
                _marks.Add(Sub(Def.RowTemplate.Mark, i));
                string icon = Sub(Def.RowTemplate.Image, i);
                // The white (held) icons read on the dark cells; off draws them translucent.
                _on.Add(string.IsNullOrEmpty(icon) ? null : icon + "-clicked");
                _off.Add(string.IsNullOrEmpty(icon) ? null : icon + "-available");
            }
        }

        private string NameOf(int i)
        {
            string label = Sub(Def.RowTemplate.Label, i);
            return string.IsNullOrEmpty(label) ? string.Empty : Env.Look.Has(label) ? Env.Look.Get(label) : label;
        }

        private static int PerRow(float width) => Mathf.Max(1, (int)((width + Gap) / (CellSize.x + Gap)));

        // The template with {row.column} replaced by row i's cells.
        private string Sub(string template, int i)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0)
            {
                return template;
            }

            _text.Clear();
            int at = 0;
            while (at < template.Length)
            {
                int open = template.IndexOf("{row.", at, System.StringComparison.Ordinal);
                int close = open < 0 ? -1 : template.IndexOf('}', open);
                if (close < 0)
                {
                    _text.Append(template, at, template.Length - at);
                    break;
                }

                _text.Append(template, at, open - at);
                _text.Append(Rows.Cell(i, template.Substring(open + 5, close - open - 5)));
                at = close + 1;
            }

            return _text.ToString();
        }
    }
}
