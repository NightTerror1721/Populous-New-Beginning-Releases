using System;

namespace Populous.Core.Inspection
{
    /// <summary>
    /// A screenful of inspection items (cards, figures, rows, bars, explanations, tables, controls) that a source fills and
    /// a view draws (AI inspector, later the level editor's panels). Reused between refreshes: <see cref="Clear"/> keeps
    /// the arrays, so filling a sheet allocates only while it grows past its largest size so far.
    /// </summary>
    public sealed class InspectionSheet
    {
        private InspectionItem[] _items = new InspectionItem[64];
        private InspectionLink[] _links = new InspectionLink[32];

        /// <summary>Number of items.</summary>
        public int Count { get; private set; }

        /// <summary>Number of links of every item.</summary>
        public int LinkCount { get; private set; }

        /// <summary>Simulation ticks per second, for <see cref="InspectionUnit.Ticks"/> and <see cref="InspectionUnit.Clock"/> values.</summary>
        public int TicksPerSecond { get; set; } = 1;

        /// <summary>Item <paramref name="index"/>.</summary>
        public ref readonly InspectionItem this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return ref _items[index];
            }
        }

        /// <summary>Link <paramref name="index"/> (an item's links are <see cref="InspectionItem.LinkStart"/> onwards).</summary>
        public ref readonly InspectionLink Link(int index)
        {
            if ((uint)index >= (uint)LinkCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return ref _links[index];
        }

        /// <summary>Empties the sheet (keeps its arrays).</summary>
        public void Clear()
        {
            Array.Clear(_items, 0, Count);
            Array.Clear(_links, 0, LinkCount);
            Count = 0;
            LinkCount = 0;
        }

        /// <summary>Adds an empty item of <paramref name="kind"/> and returns it to fill.</summary>
        public ref InspectionItem Add(InspectionItemKind kind)
        {
            if (Count == _items.Length)
            {
                Array.Resize(ref _items, _items.Length * 2);
            }

            ref InspectionItem item = ref _items[Count++];
            item = default;
            item.Kind = kind;
            item.LinkStart = LinkCount;
            return ref item;
        }

        /// <summary>Adds a link to the last item.</summary>
        /// <exception cref="InvalidOperationException">The sheet is empty.</exception>
        public void AddLink(string key, InspectionValue value, int action, int arg)
        {
            if (Count == 0)
            {
                throw new InvalidOperationException("A link needs an item before it.");
            }

            if (LinkCount == _links.Length)
            {
                Array.Resize(ref _links, _links.Length * 2);
            }

            _links[LinkCount++] = new InspectionLink(key, value, action, arg);
            _items[Count - 1].LinkCount++;
        }

        /// <summary>Starts a card titled <paramref name="key"/>.</summary>
        public void Card(string key, InspectionTone tone = InspectionTone.Neutral)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Card);
            item.Key = key;
            item.Tone = tone;
        }

        /// <summary>A heading without a frame.</summary>
        public void Group(string key)
        {
            Add(InspectionItemKind.Group).Key = key;
        }

        /// <summary>A key figure with an optional small line (<paramref name="detail"/>, args <paramref name="a"/>, <paramref name="b"/>).</summary>
        public void Metric(string key, InspectionValue value, string detail = null, InspectionValue a = default, InspectionValue b = default)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Metric);
            item.Key = key;
            item.V0 = value;
            item.Detail = detail;
            item.V1 = a;
            item.V2 = b;
        }

        /// <summary>A label and a value.</summary>
        public void Row(string key, InspectionValue value, InspectionTone tone = InspectionTone.Neutral)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Row);
            item.Key = key;
            item.V0 = value;
            item.Tone = tone;
        }

        /// <summary>A literal label and a value.</summary>
        public void RowText(string text, InspectionValue value, InspectionTone tone = InspectionTone.Neutral)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Row);
            item.Text = text;
            item.V0 = value;
            item.Tone = tone;
        }

        /// <summary>A bar of <paramref name="value"/> out of <paramref name="max"/>, with an optional marker.</summary>
        public void Meter(string key, InspectionValue value, InspectionValue max, InspectionValue marker = default,
            InspectionTone tone = InspectionTone.Neutral)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Meter);
            item.Key = key;
            item.V0 = value;
            item.V1 = max;
            item.V2 = marker;
            item.Tone = tone;
        }

        /// <summary>An explanation: title and body templates with up to five arguments; links follow with <see cref="AddLink"/>.</summary>
        public void Note(InspectionTone tone, string key, string detail, InspectionValue a = default, InspectionValue b = default,
            InspectionValue c = default, InspectionValue d = default, InspectionValue e = default)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Note);
            item.Tone = tone;
            item.Key = key;
            item.Detail = detail;
            item.V0 = a;
            item.V1 = b;
            item.V2 = c;
            item.V3 = d;
            item.V4 = e;
        }

        /// <summary>A table header (column title keys; null for fewer columns).</summary>
        public void Columns(string a, string b = null, string c = null, string d = null, string e = null)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Columns);
            item.V0 = InspectionValue.Key(a);
            item.V1 = InspectionValue.Key(b);
            item.V2 = InspectionValue.Key(c);
            item.V3 = InspectionValue.Key(d);
            item.V4 = InspectionValue.Key(e);
        }

        /// <summary>A table row.</summary>
        public void Cells(InspectionTone tone, InspectionValue a, InspectionValue b = default, InspectionValue c = default,
            InspectionValue d = default, InspectionValue e = default)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Cells);
            item.Tone = tone;
            item.V0 = a;
            item.V1 = b;
            item.V2 = c;
            item.V3 = d;
            item.V4 = e;
        }

        /// <summary>A pill to pick: label <paramref name="key"/> (or <paramref name="label"/> when the key is null), a badge.</summary>
        public void Choice(string key, InspectionValue label, bool selected, int action, int arg, InspectionValue badge = default,
            InspectionTone tone = InspectionTone.Neutral)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Choice);
            item.Key = key;
            item.V0 = label;
            item.V1 = badge;
            item.Selected = selected;
            item.Action = action;
            item.Arg = arg;
            item.Tone = tone;
        }

        /// <summary>A button.</summary>
        public void Button(string key, int action, int arg = 0)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Button);
            item.Key = key;
            item.Action = action;
            item.Arg = arg;
        }

        /// <summary>An edit box holding <paramref name="value"/>.</summary>
        public void Input(InspectionValue value, int action, int arg = 0)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Input);
            item.V0 = value;
            item.Action = action;
            item.Arg = arg;
        }

        /// <summary>A parameter row.</summary>
        public void Parameter(string key, string id, InspectionValue value, InspectionValue source, bool selected, bool changed,
            int action, int arg)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Parameter);
            item.Key = key;
            item.Text = id;
            item.V0 = value;
            item.V1 = source;
            item.Selected = selected;
            item.Tone = changed ? InspectionTone.Accent : InspectionTone.Neutral;
            item.Action = action;
            item.Arg = arg;
        }

        /// <summary>A log line: time, source and a sentence whose arguments are <paramref name="c"/> … <paramref name="e"/> ({2} … {4}).</summary>
        public void Log(InspectionTone tone, long tick, string source, string sentence, InspectionValue c = default,
            InspectionValue d = default, InspectionValue e = default)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Log);
            item.Tone = tone;
            item.V0 = InspectionValue.Clock(tick);
            item.V1 = InspectionValue.Key(source);
            item.Key = sentence;
            item.V2 = c;
            item.V3 = d;
            item.V4 = e;
        }

        /// <summary>A paragraph from a template.</summary>
        public void Text(string key, InspectionValue a = default, InspectionValue b = default, InspectionValue c = default)
        {
            ref InspectionItem item = ref Add(InspectionItemKind.Text);
            item.Key = key;
            item.V0 = a;
            item.V1 = b;
            item.V2 = c;
        }

        /// <summary>A paragraph of literal text.</summary>
        public void Literal(string text)
        {
            Add(InspectionItemKind.Text).Text = text;
        }
    }
}
