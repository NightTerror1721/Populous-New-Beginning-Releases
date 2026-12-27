using System.Collections.Generic;
using Populous.Data.Ui;
using Populous.UI.Menus.Screens;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Lines rising through the view in a loop: the credits. Each line comes from a row of its binding
    /// (<see cref="CreditsRows"/>' columns): centred, wrapped to the view's width, a role or section 30 px below what came
    /// before, names under it. The lines start just under the view and rise 1 px every 16 ms (62.5 px/s at 480 px high), 4
    /// times as fast while Accept (Space) is held; after the last line a view's height and 20 px pass before they start again.
    /// </summary>
    public sealed class RollView : WidgetView
    {
        /// <summary>Rise, virtual px a second (the original: 1 px each 16 ms).</summary>
        public const float Speed = 62.5f;

        /// <summary>How many times faster while Accept is held (the original: 1 px each 4 ms on Space).</summary>
        public const float HurryFactor = 4f;

        /// <summary>Gap above a role or a section, px.</summary>
        public const float RoleGap = 30f;

        /// <summary>Extra gap between the last line and the next start, besides the view's height.</summary>
        public const float LoopGap = 20f;

        private const float Margin = 16f;
        private const float HeadingSize = 30f;
        private const float SectionSize = MenuLook.TitleSize - 2f;
        private const float RoleSize = MenuLook.ItemSize;
        private const float LineSize = 16f;
        private const float NameSize = 18f;
        private const float LineGap = 3f; // under each label: the front end's text shadow stays off the line above

        private readonly List<Line> _lines = new List<Line>();
        private RectTransform _content;
        private IMenuRows _rows;
        private int _rowsVersion = -1;
        private float _height; // all the lines, px
        private float _blank; // one empty line, px
        private float _y; // the first line's top, px below the view's top
        private bool _started;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Roll;

        /// <inheritdoc/>
        public override bool Focusable => false;

        /// <summary>The first line's top, px below the view's top (it starts just under the view and goes negative).</summary>
        public float Offset => _y;

        /// <summary>The height of all the lines, px.</summary>
        public float ContentHeight => _height;

        /// <summary>Lines with a label (not blank).</summary>
        public int LabelCount
        {
            get
            {
                int n = 0;
                foreach (Line l in _lines)
                {
                    n += l.Label != null ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>Labels shown now (inside the view).</summary>
        public int ShownCount
        {
            get
            {
                int n = 0;
                foreach (Line l in _lines)
                {
                    n += l.Label != null && l.Label.gameObject.activeSelf ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>The text of line <paramref name="i"/> (blank lines: empty), in order.</summary>
        public string TextAt(int i) => i >= 0 && i < _lines.Count && _lines[i].Label != null ? _lines[i].Label.text : string.Empty;

        /// <summary>Line count (blank lines included).</summary>
        public int LineCount => _lines.Count;

        /// <summary>The top of line <paramref name="i"/> within the lines, px.</summary>
        public float LineTop(int i) => i >= 0 && i < _lines.Count ? _lines[i].Top : 0f;

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _content = ScreenView.NewRect("Roll", parent);
            _rows = Env.Binding.Rows(Def.Bind);
            _rowsVersion = -1;
            _started = false;
            _y = 0f;
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            FreeLines();
            if (_content != null)
            {
                ScreenView.Drop(_content.gameObject);
                _content = null;
            }

            _rows = null;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            if (!_started)
            {
                _started = true;
                _y = rect.height + 1f; // The original: the first line starts one pixel below the view
            }

            Build();
            Move();
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            if (Build())
            {
                Move();
            }
        }

        /// <inheritdoc/>
        public override bool Tick(float seconds)
        {
            if (!_started || _content == null)
            {
                return false;
            }

            _y -= Speed * (Env.Hurry ? HurryFactor : 1f) * seconds;
            float cycle = _height + Rect.height + LoopGap;
            float start = Rect.height + 1f;
            if (cycle > 0f && _y <= start - cycle)
            {
                _y += cycle; // the next pass: a view's height and 20 px after the last line
            }

            Move();
            return false; // moved here: the screen need not refresh
        }

        // Makes the labels when the rows changed, sets their texts and styles, and lays them out when a text changed. True when
        // it laid out.
        private bool Build()
        {
            if (_content == null || Rect.width <= 0f)
            {
                return false;
            }

            bool layout = false;
            int version = _rows != null ? _rows.Version : 0;
            if (version != _rowsVersion)
            {
                _rowsVersion = version;
                FreeLines();
                int count = _rows != null ? _rows.Count : 0;
                for (int i = 0; i < count; i++)
                {
                    CreditsRows.TryStyle(_rows.Cell(i, "style"), out CreditsLineStyle style);
                    var line = new Line { Style = style, Row = i, Count = 1 };
                    if (style == CreditsLineStyle.Blank)
                    {
                        line.Count = int.TryParse(_rows.Cell(i, "count"), out int n) && n > 0 ? n : 1;
                    }
                    else
                    {
                        line.Label = Label(_content, RoleOf(style), SizeOf(style));
                        line.Label.alignment = TextAlignmentOptions.Top;
                        line.Label.textWrappingMode = TextWrappingModes.Normal;
                    }

                    _lines.Add(line);
                }

                layout = true;
            }

            foreach (Line line in _lines)
            {
                if (line.Label == null)
                {
                    continue;
                }

                Env.Look.Style(line.Label, RoleOf(line.Style), SizeOf(line.Style));
                string key = _rows.Cell(line.Row, "key");
                string text = key != null ? Env.Look.Get(key) : _rows.Cell(line.Row, "text") ?? string.Empty;
                if (!string.Equals(line.Label.text, text, System.StringComparison.Ordinal))
                {
                    line.Label.text = text;
                    layout = true; // a new language: heights may change
                }
            }

            if (layout || !Mathf.Approximately(_content.sizeDelta.x, Rect.width))
            {
                Layout();
                return true;
            }

            return false;
        }

        private void Layout()
        {
            float width = Mathf.Max(1f, Rect.width - (2f * Margin));
            _content.sizeDelta = new Vector2(Rect.width, 0f);
            _blank = 0f;
            foreach (Line line in _lines)
            {
                if (line.Label != null && line.Style == CreditsLineStyle.Name)
                {
                    _blank = line.Label.GetPreferredValues("Ag", width, 0f).y + LineGap;
                    break;
                }
            }

            if (_blank <= 0f)
            {
                _blank = LineSize * 1.25f;
            }

            float y = 0f;
            for (int i = 0; i < _lines.Count; i++)
            {
                Line line = _lines[i];
                if (line.Style == CreditsLineStyle.Role || line.Style == CreditsLineStyle.Section || (line.Style == CreditsLineStyle.Heading && i > 0))
                {
                    y += RoleGap;
                }

                line.Top = y;
                if (line.Label == null)
                {
                    y += _blank * line.Count;
                }
                else
                {
                    float h = line.Label.GetPreferredValues(line.Label.text, width, 0f).y;
                    line.Height = h;
                    TextPool.Place(line.Label, new Rect(Margin, y, width, h));
                    y += h + LineGap;
                }

                _lines[i] = line;
            }

            _height = y;
        }

        // The lines at the offset: the content moves, labels outside the view are switched off.
        private void Move()
        {
            if (_content == null)
            {
                return;
            }

            _content.anchoredPosition = new Vector2(Rect.x, -(Rect.y + Mathf.Round(_y)));
            foreach (Line line in _lines)
            {
                if (line.Label == null)
                {
                    continue;
                }

                float top = _y + line.Top;
                bool on = top + line.Height > 0f && top < Rect.height;
                if (line.Label.gameObject.activeSelf != on)
                {
                    line.Label.gameObject.SetActive(on);
                }
            }
        }

        private void FreeLines()
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                TextMeshProUGUI label = _lines[i].Label;
                if (label != null)
                {
                    label.gameObject.SetActive(true);
                    Free(ref label);
                }
            }

            _lines.Clear();
            _height = 0f;
        }

        private static MenuTextRole RoleOf(CreditsLineStyle style)
        {
            switch (style)
            {
                case CreditsLineStyle.Heading:
                case CreditsLineStyle.Section:
                case CreditsLineStyle.Role:
                    return MenuTextRole.Title; // The original draws a title in its own font and colour
                default:
                    return MenuTextRole.Highlight; // names: the bright ramp (the normal one is too dark on the picture)
            }
        }

        private static float SizeOf(CreditsLineStyle style)
        {
            switch (style)
            {
                case CreditsLineStyle.Heading:
                    return HeadingSize;
                case CreditsLineStyle.Section:
                    return SectionSize;
                case CreditsLineStyle.Role:
                    return RoleSize;
                case CreditsLineStyle.Name:
                    return NameSize;
                default:
                    return LineSize;
            }
        }

        private struct Line
        {
            public CreditsLineStyle Style;
            public int Row;
            public int Count;
            public float Top;
            public float Height;
            public TextMeshProUGUI Label;
        }
    }
}
