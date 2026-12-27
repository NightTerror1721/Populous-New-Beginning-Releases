using Populous.Core.Inspection;
using TMPro;
using UnityEngine;

namespace Populous.UI.Inspection
{
    /// <summary>The layout of <see cref="InspectorView"/>: places each item of the sheets in pooled lines, top to bottom.</summary>
    public sealed partial class InspectorView
    {
        // A click on the title's ✕ (no source action uses it).
        private const int CloseAction = int.MinValue;
        private const float CardPad = 8f;
        private const float PillHeight = 22f;
        private const float MetricHeight = 54f;

        private InspectorWidgetPool _pool;
        private float _width;
        private float _y;
        private float _left;
        private float _inner;
        private float _flowX;
        private float _flowY;
        private float _flowHeight;
        private bool _flowing;
        private bool _inCard;
        private float _cardTop;
        private int _columns;
        private bool _inputUsed;
        private long _inputValue = long.MinValue;
        private readonly float[] _columnX = new float[InspectionItem.ValueCount];
        private readonly float[] _columnWidth = new float[InspectionItem.ValueCount];

        private void Rebuild()
        {
            _bar.Clear();
            _tabs.Clear();
            _header.Clear();
            _body.Clear();
            _source.BuildBar(_bar);
            _source.BuildTabs(_tabs);
            _source.BuildHeader(_header);
            _source.BuildBody(_body);
            _ticksPerSecond = Mathf.Max(1, Mathf.Max(_header.TicksPerSecond, _body.TicksPerSecond));

            // The fixed top: title, bar, header, tabs and the search field.
            _topLines.Begin();
            BeginArea(_topLines, InspectorLook.Width - 2f * InspectorLook.Pad, InspectorLook.Pad);
            Title();
            Lay(_bar);
            Lay(_header);
            Lay(_tabs);
            EndFlow();
            bool searchable = _source.Searchable;
            InspectorWidget.Show(_search, searchable);
            if (searchable)
            {
                InspectorWidget.Place((RectTransform)_search.transform, _left, _y, _width, 26f);
                ((TextMeshProUGUI)_search.placeholder).text = _texts.Get("insp.search");
                if (!_search.isFocused && _search.text != (_source.Search ?? string.Empty))
                {
                    _search.SetTextWithoutNotify(_source.Search ?? string.Empty);
                }

                _y += 26f + InspectorLook.Gap;
            }

            _topLines.End();
            float topHeight = _y + 4f;
            _top.sizeDelta = new Vector2(0f, topHeight);
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(0f, InspectorLook.Pad);
            _viewport.offsetMax = new Vector2(0f, -topHeight);

            // The scrolling body; a new tab starts at its top.
            int tab = SelectedTab();
            if (tab != _lastTab)
            {
                _lastTab = tab;
                _content.anchoredPosition = Vector2.zero;
            }

            _bodyLines.Begin();
            _cards.Begin();
            _inputUsed = false;
            BeginArea(_bodyLines, InspectorLook.Width - 2f * InspectorLook.Pad, 0f);
            Lay(_body);
            EndFlow();
            CloseCard();
            _bodyLines.End();
            _cards.End();
            if (!_inputUsed)
            {
                InspectorWidget.Show(_input, false);
                _inputArg = int.MinValue;
            }

            _content.sizeDelta = new Vector2(0f, _y + InspectorLook.Pad);
        }

        private int SelectedTab()
        {
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].Selected)
                {
                    return _tabs[i].Arg;
                }
            }

            return -1;
        }

        private void BeginArea(InspectorWidgetPool pool, float width, float y)
        {
            _pool = pool;
            _width = width;
            _left = InspectorLook.Pad;
            _inner = width;
            _y = y;
            _flowing = false;
            _inCard = false;
            _columns = 0;
        }

        private void Title()
        {
            InspectorWidget line = _pool.Next();
            line.Begin(_left, _y, _width, 24f, 0, 0);
            _text.Clear().Append(_texts.Get(_titleKey));
            line.Text(0, _text, 0f, 2f, _width - 40f, 22f, 16f, InspectorLook.Ink, TextAlignmentOptions.Left, false, FontStyles.Bold);
            _y += 28f;

            InspectorWidget close = _pool.Next();
            close.Begin(_left + _width - 24f, _y - 28f, 24f, 22f, CloseAction, 0);
            close.Background(InspectorLook.Pill, 5f);
            _text.Clear().Append('✕');
            close.Text(0, _text, 0f, 0f, 24f, 22f, InspectorLook.Text, InspectorLook.Muted, TextAlignmentOptions.Center);
        }

        private void Lay(InspectionSheet sheet)
        {
            for (int i = 0; i < sheet.Count; i++)
            {
                ref readonly InspectionItem item = ref sheet[i];
                switch (item.Kind)
                {
                    case InspectionItemKind.Card:
                        Card(item);
                        break;
                    case InspectionItemKind.Group:
                        Group(item);
                        break;
                    case InspectionItemKind.Metric:
                        Metric(item);
                        break;
                    case InspectionItemKind.Row:
                        Row(item);
                        break;
                    case InspectionItemKind.Meter:
                        Meter(item);
                        break;
                    case InspectionItemKind.Note:
                        Note(item);
                        break;
                    case InspectionItemKind.Columns:
                        Columns(item);
                        break;
                    case InspectionItemKind.Cells:
                        Cells(item);
                        break;
                    case InspectionItemKind.Choice:
                    case InspectionItemKind.Button:
                        Pill(item);
                        break;
                    case InspectionItemKind.Input:
                        Field(item);
                        break;
                    case InspectionItemKind.Parameter:
                        Parameter(item);
                        break;
                    case InspectionItemKind.Log:
                        Log(item);
                        break;
                    default:
                        Paragraph(item);
                        break;
                }

                for (int l = 0; l < item.LinkCount; l++)
                {
                    Chip(sheet.Link(item.LinkStart + l));
                }

                if (item.LinkCount > 0)
                {
                    EndFlow();
                }
            }
        }

        // ---- Blocks ----

        private void Card(in InspectionItem item)
        {
            EndFlow();
            CloseCard();
            _y += _y > 0f ? 8f : 0f;
            _cardTop = _y;
            _inCard = true;
            _left = InspectorLook.Pad + CardPad;
            _inner = _width - 2f * CardPad;
            InspectorWidget line = Line(20f, 0, 0);
            _text.Clear().Append(_texts.Get(item.Key));
            line.Text(0, _text, 0f, 4f, _inner, 16f, InspectorLook.Small, InspectorLook.Of(item.Tone, InspectorLook.Muted),
                TextAlignmentOptions.Left, false, FontStyles.Bold | FontStyles.UpperCase);
            _y += 24f;
            _columns = 0;
        }

        private void Group(in InspectionItem item)
        {
            EndFlow();
            CloseCard();
            _y += _y > 0f ? 6f : 0f;
            InspectorWidget line = Line(24f, 0, 0);
            line.Background(InspectorLook.CardHead, 5f);
            _text.Clear().Append(_texts.Get(item.Key));
            line.Text(0, _text, 8f, 3f, _inner - 16f, 18f, InspectorLook.Text, InspectorLook.Ink, TextAlignmentOptions.Left, false, FontStyles.Bold);
            _y += 26f;
        }

        private void CloseCard()
        {
            if (!_inCard)
            {
                return;
            }

            EndFlow();
            InspectorWidget back = _cards.Next();
            back.Begin(InspectorLook.Pad, _cardTop, _width, _y - _cardTop + CardPad - 2f, 0, 0);
            back.Background(InspectorLook.Card, 8f);
            _y += CardPad;
            _inCard = false;
            _left = InspectorLook.Pad;
            _inner = _width;
        }

        private void Metric(in InspectionItem item)
        {
            float width = (_inner - InspectorLook.Gap) * 0.5f;
            Flow(width, MetricHeight, out float x, out float y);
            InspectorWidget tile = _pool.Next();
            tile.Begin(x, y, width, MetricHeight, 0, 0);
            tile.Background(InspectorLook.Pill, 6f);
            _text.Clear().Append(_texts.Get(item.Key));
            tile.Text(0, _text, 8f, 5f, width - 16f, 14f, InspectorLook.Small, InspectorLook.Muted);
            _text.Clear();
            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            tile.Text(1, _text, 8f, 17f, width - 16f, 24f, InspectorLook.Big, InspectorLook.Of(item.Tone, InspectorLook.Ink),
                TextAlignmentOptions.Left, false, FontStyles.Bold);
            if (item.Detail != null)
            {
                _text.Clear();
                _texts.AppendTemplate(_text, item.Detail, item, _ticksPerSecond);
                tile.Text(2, _text, 8f, 38f, width - 16f, 14f, InspectorLook.Small, InspectorLook.Muted);
            }
        }

        private void Row(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(20f, 0, 0);
            _text.Clear().Append(item.Key != null ? _texts.Get(item.Key) : item.Text);
            line.Text(0, _text, 0f, 1f, _inner * 0.6f, 18f, InspectorLook.Text, InspectorLook.Muted);
            _text.Clear();
            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            line.Text(1, _text, _inner * 0.6f, 1f, _inner * 0.4f, 18f, InspectorLook.Text, InspectorLook.Of(item.Tone, InspectorLook.Ink),
                TextAlignmentOptions.Right);
            _y += 20f;
        }

        private void Meter(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(32f, 0, 0);
            _text.Clear().Append(_texts.Get(item.Key));
            line.Text(0, _text, 0f, 0f, _inner * 0.6f, 16f, InspectorLook.Text, InspectorLook.Muted);
            _text.Clear();
            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            if (!item.V1.IsNone)
            {
                _text.Append(" / ");
                _texts.AppendValue(_text, item.V1, _ticksPerSecond);
            }

            line.Text(1, _text, _inner * 0.6f, 0f, _inner * 0.4f, 16f, InspectorLook.Text, InspectorLook.Ink, TextAlignmentOptions.Right);
            float max = item.V1.Number > 0 ? item.V1.Number : 1f;
            float marker = item.V2.IsNone ? -1f : item.V2.Number / max;
            line.Meter(0f, 20f, _inner, item.V0.Number / max, marker, InspectorLook.Of(item.Tone, InspectorLook.Accent));
            _y += 32f;
        }

        private void Note(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(30f, 0, 0);
            Color tone = InspectorLook.Of(item.Tone, InspectorLook.Muted);
            line.Background(_inCard ? InspectorLook.Pill : InspectorLook.Card, 5f);
            line.LeftStrip(tone);
            float textWidth = _inner - 20f;
            _text.Clear();
            _texts.AppendTemplate(_text, item.Key, item, _ticksPerSecond);
            line.Text(0, _text, 12f, 6f, textWidth, 18f, InspectorLook.Text, InspectorLook.Ink, TextAlignmentOptions.TopLeft, true, FontStyles.Bold);
            float title = Mathf.Max(16f, line.HeightOf(0));
            line.Move(0, 12f, 6f, textWidth, title);
            float height = 6f + title + 6f;
            if (item.Detail != null)
            {
                _text.Clear();
                _texts.AppendTemplate(_text, item.Detail, item, _ticksPerSecond);
                line.Text(1, _text, 12f, height - 3f, textWidth, 16f, InspectorLook.Small + 1f, InspectorLook.Muted, TextAlignmentOptions.TopLeft, true);
                float detail = line.HeightOf(1);
                line.Move(1, 12f, height - 3f, textWidth, detail);
                height += detail;
            }

            line.Resize(_inner, height);
            _y += height + InspectorLook.Gap;
        }

        private void Columns(in InspectionItem item)
        {
            EndFlow();
            _columns = 0;
            for (int c = 0; c < InspectionItem.ValueCount; c++)
            {
                if (!item.Value(c).IsNone)
                {
                    _columns = c + 1;
                }
            }

            // The first column (a name) gets a share and a half.
            float unit = _inner / (_columns + 0.5f);
            float x = 0f;
            for (int c = 0; c < _columns; c++)
            {
                _columnX[c] = x;
                _columnWidth[c] = c == 0 ? unit * 1.5f : unit;
                x += _columnWidth[c];
            }

            InspectorWidget line = Line(18f, 0, 0);
            for (int c = 0; c < _columns; c++)
            {
                _text.Clear();
                _texts.AppendValue(_text, item.Value(c), _ticksPerSecond);
                TextAlignmentOptions align = c == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
                line.Text(c, _text, _columnX[c], 1f, _columnWidth[c] - 4f, 16f, InspectorLook.Small, InspectorLook.Muted,
                    align, false, FontStyles.UpperCase);
            }

            _y += 18f;
        }

        private void Cells(in InspectionItem item)
        {
            EndFlow();
            int columns = _columns > 0 ? _columns : InspectionItem.ValueCount;
            if (_columns == 0)
            {
                float width = _inner / columns;
                for (int c = 0; c < columns; c++)
                {
                    _columnX[c] = c * width;
                    _columnWidth[c] = width;
                }
            }

            InspectorWidget line = Line(20f, 0, 0);
            for (int c = 0; c < columns; c++)
            {
                _text.Clear();
                _texts.AppendValue(_text, item.Value(c), _ticksPerSecond);
                Color colour = c == 0 ? InspectorLook.Of(item.Tone, InspectorLook.Ink) : InspectorLook.Ink;
                TextAlignmentOptions align = c == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
                line.Text(c, _text, _columnX[c], 1f, _columnWidth[c] - 4f, 18f, InspectorLook.Text, colour, align);
            }

            _y += 20f;
        }

        private void Field(in InspectionItem item)
        {
            EndFlow();
            _inputUsed = true;
            InspectorWidget.Show(_input, true);
            InspectorWidget.Place((RectTransform)_input.transform, _left, _y, _inner, 26f);
            ((TextMeshProUGUI)_input.placeholder).text = _texts.Get("insp.value");
            // Unfocused, the field shows the current value (a typed value may have been clamped, refused or reset).
            if (!_input.isFocused && (_inputAction != item.Action || _inputArg != item.Arg || _inputValue != item.V0.Number))
            {
                _text.Clear();
                _texts.AppendValue(_text, item.V0, _ticksPerSecond);
                _input.SetTextWithoutNotify(_text.ToString());
                _inputValue = item.V0.Number;
            }

            _inputAction = item.Action;
            _inputArg = item.Arg;
            _y += 26f + InspectorLook.Gap;
        }

        private void Parameter(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(22f, item.Action, item.Arg);
            line.Background(item.Selected ? InspectorLook.PillOn : InspectorLook.Panel * new Color(1f, 1f, 1f, 0f), 4f);
            _text.Clear().Append(_texts.Get(item.Key));
            line.Text(0, _text, 6f, 2f, _inner * 0.56f, 18f, InspectorLook.Text, InspectorLook.Ink);
            _text.Clear();
            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            FontStyles weight = item.Tone == InspectionTone.Accent ? FontStyles.Bold : FontStyles.Normal;
            line.Text(1, _text, _inner * 0.56f, 2f, _inner * 0.24f, 18f, InspectorLook.Text,
                InspectorLook.Of(item.Tone, InspectorLook.Ink), TextAlignmentOptions.Right, false, weight);
            _text.Clear();
            _texts.AppendValue(_text, item.V1, _ticksPerSecond);
            line.Text(2, _text, _inner * 0.81f, 3f, _inner * 0.19f - 6f, 16f, InspectorLook.Small, InspectorLook.Muted, TextAlignmentOptions.Right);
            _y += 23f;
        }

        private void Log(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(18f, 0, 0);
            _text.Clear();
            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            line.Text(0, _text, 0f, 1f, 42f, 16f, InspectorLook.Small, InspectorLook.Muted);
            _text.Clear();
            _texts.AppendValue(_text, item.V1, _ticksPerSecond);
            line.Text(1, _text, 44f, 1f, 84f, 16f, InspectorLook.Small, InspectorLook.Accent);
            _text.Clear();
            _texts.AppendTemplate(_text, item.Key, item, _ticksPerSecond);
            float width = _inner - 132f;
            line.Text(2, _text, 132f, 0f, width, 18f, InspectorLook.Text, InspectorLook.Of(item.Tone, InspectorLook.Ink),
                TextAlignmentOptions.TopLeft, true);
            float height = Mathf.Max(18f, line.HeightOf(2));
            line.Move(2, 132f, 0f, width, height);
            line.Resize(_inner, height);
            _y += height + 2f;
        }

        private void Paragraph(in InspectionItem item)
        {
            EndFlow();
            InspectorWidget line = Line(18f, 0, 0);
            _text.Clear();
            if (item.Key != null)
            {
                _texts.AppendTemplate(_text, item.Key, item, _ticksPerSecond);
            }
            else
            {
                _text.Append(item.Text);
            }

            line.Text(0, _text, 0f, 0f, _inner, 18f, InspectorLook.Text, InspectorLook.Muted, TextAlignmentOptions.TopLeft, true);
            float height = Mathf.Max(18f, line.HeightOf(0));
            line.Move(0, 0f, 0f, _inner, height);
            line.Resize(_inner, height);
            _y += height + InspectorLook.Gap;
        }

        // ---- Pills (choices, buttons, links) flow left to right ----

        private void Pill(in InspectionItem item)
        {
            _text.Clear();
            if (item.Key != null)
            {
                _text.Append(_texts.Get(item.Key));
                if (!item.V0.IsNone)
                {
                    _text.Append(' ');
                }
            }

            _texts.AppendValue(_text, item.V0, _ticksPerSecond);
            if (!item.V1.IsNone)
            {
                _text.Append("  <color=").Append(Hex(item.Tone)).Append('>');
                _texts.AppendValue(_text, item.V1, _ticksPerSecond);
                _text.Append("</color>");
            }

            Color fill = item.Selected ? InspectorLook.PillOn : InspectorLook.Pill;
            Color ink = item.Selected ? InspectorLook.Ink
                : item.V1.IsNone ? InspectorLook.Of(item.Tone, InspectorLook.Ink) : InspectorLook.Ink;
            PlacePill(item.Action, item.Arg, fill, ink, item.Kind == InspectionItemKind.Button);
        }

        private void Chip(in InspectionLink link)
        {
            _text.Clear().Append(_texts.Get(link.Key));
            if (!link.Value.IsNone)
            {
                _text.Append(": ");
                _texts.AppendValue(_text, link.Value, _ticksPerSecond);
            }

            _text.Append(" ›");
            PlacePill(link.Action, link.Arg, InspectorLook.Track, InspectorLook.Accent, false);
        }

        private void PlacePill(int action, int arg, Color fill, Color ink, bool button)
        {
            InspectorWidget pill = _pool.Next();
            pill.Begin(0f, 0f, 400f, PillHeight, action, arg);
            FontStyles weight = button ? FontStyles.Bold : FontStyles.Normal;
            pill.Text(0, _text, 9f, 0f, 400f, PillHeight, InspectorLook.Small + 1f, ink, TextAlignmentOptions.Left, false, weight);
            float width = Mathf.Min(_inner, pill.WidthOf(0) + 18f);
            Flow(width, PillHeight, out float x, out float y);
            pill.Rect.anchoredPosition = new Vector2(x, -y);
            pill.Resize(width, PillHeight);
            pill.Move(0, 9f, 0f, width - 14f, PillHeight);
            pill.Background(fill, PillHeight * 0.5f);
        }

        private void Flow(float width, float height, out float x, out float y)
        {
            if (!_flowing)
            {
                _flowing = true;
                _flowX = 0f;
                _flowY = _y;
                _flowHeight = 0f;
            }
            else if (_flowX + width > _inner + 0.5f)
            {
                _flowX = 0f;
                _flowY += _flowHeight + InspectorLook.Gap;
                _flowHeight = 0f;
            }

            x = _left + _flowX;
            y = _flowY;
            _flowX += width + InspectorLook.Gap;
            _flowHeight = Mathf.Max(_flowHeight, height);
        }

        private void EndFlow()
        {
            if (_flowing)
            {
                _flowing = false;
                _y = _flowY + _flowHeight + InspectorLook.Gap;
            }
        }

        private InspectorWidget Line(float height, int action, int arg)
        {
            InspectorWidget line = _pool.Next();
            line.Begin(_left, _y, _inner, height, action, arg);
            return line;
        }

        private static string Hex(InspectionTone tone)
        {
            switch (tone)
            {
                case InspectionTone.Good: return "#4cc38a";
                case InspectionTone.Warning: return "#f0b429";
                case InspectionTone.Bad: return "#ef5350";
                case InspectionTone.Accent: return "#5aa9ff";
                default: return "#8b95a5";
            }
        }
    }
}
