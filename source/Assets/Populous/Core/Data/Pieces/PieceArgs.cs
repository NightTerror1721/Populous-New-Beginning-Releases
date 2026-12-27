using System;
using System.Collections.Generic;

namespace Populous.Data.Pieces
{
    /// <summary>
    /// The raw argument tree of a piece use as the content file holds it (plan F10.1): numbers, bools, texts, lists and
    /// objects, immutable. The data layer keeps it uninterpreted; the simulation's piece compiler checks it against the
    /// piece's schema and turns it into ints. Equality is structural.
    /// </summary>
    public sealed class PieceArgs : IEquatable<PieceArgs>
    {
        private static readonly PieceArgs[] NoItems = Array.Empty<PieceArgs>();
        private static readonly string[] NoKeys = Array.Empty<string>();

        private readonly PieceArgs[] _items;
        private readonly string[] _keys;

        private PieceArgs(PieceArgsKind kind, long number, string text, PieceArgs[] items, string[] keys)
        {
            Kind = kind;
            Number = number;
            Text = text;
            _items = items ?? NoItems;
            _keys = keys ?? NoKeys;
        }

        /// <summary>The empty value.</summary>
        public static PieceArgs Null { get; } = new PieceArgs(PieceArgsKind.Null, 0, null, null, null);

        /// <summary>An empty object (a piece use without arguments).</summary>
        public static PieceArgs Empty { get; } = new PieceArgs(PieceArgsKind.Object, 0, null, null, null);

        /// <summary>What the node holds.</summary>
        public PieceArgsKind Kind { get; }

        /// <summary>The number (<see cref="PieceArgsKind.Int"/>) or 1 / 0 (<see cref="PieceArgsKind.Bool"/>).</summary>
        public long Number { get; }

        /// <summary>The text (<see cref="PieceArgsKind.Text"/>).</summary>
        public string Text { get; }

        /// <summary>Items of a list, or values of an object in key order.</summary>
        public IReadOnlyList<PieceArgs> Items => _items;

        /// <summary>Keys of an object, in file order.</summary>
        public IReadOnlyList<string> Keys => _keys;

        /// <summary>Items or entries.</summary>
        public int Count => _items.Length;

        /// <summary>True for a text that names an instance parameter (<c>"$name"</c>).</summary>
        public bool IsParameter => Kind == PieceArgsKind.Text && Text.Length > 1 && Text[0] == '$';

        /// <summary>A number.</summary>
        public static PieceArgs Of(long number) => new PieceArgs(PieceArgsKind.Int, number, null, null, null);

        /// <summary>A bool.</summary>
        public static PieceArgs Of(bool value) => new PieceArgs(PieceArgsKind.Bool, value ? 1 : 0, null, null, null);

        /// <summary>A text.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
        public static PieceArgs Of(string text) =>
            new PieceArgs(PieceArgsKind.Text, 0, text ?? throw new ArgumentNullException(nameof(text)), null, null);

        /// <summary>A list.</summary>
        public static PieceArgs ListOf(IReadOnlyList<PieceArgs> items) => new PieceArgs(PieceArgsKind.List, 0, null, CopyItems(items), null);

        /// <summary>A list.</summary>
        public static PieceArgs ListOf(params PieceArgs[] items) => ListOf((IReadOnlyList<PieceArgs>)items);

        /// <summary>An object with these entries (keys unique).</summary>
        /// <exception cref="ArgumentException">A key is empty or listed twice.</exception>
        public static PieceArgs ObjectOf(IReadOnlyList<KeyValuePair<string, PieceArgs>> entries)
        {
            int count = entries?.Count ?? 0;
            var keys = new string[count];
            var items = new PieceArgs[count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string key = entries[i].Key;
                if (string.IsNullOrEmpty(key) || !seen.Add(key))
                {
                    throw new ArgumentException("argument key \"" + key + "\" is empty or listed twice");
                }

                keys[i] = key;
                items[i] = entries[i].Value ?? Null;
            }

            return new PieceArgs(PieceArgsKind.Object, 0, null, items, keys);
        }

        /// <summary>An object from key / value pairs: <c>ObjectOf(("radius", PieceArgs.Of(3)), …)</c>.</summary>
        public static PieceArgs ObjectOf(params (string Key, PieceArgs Value)[] entries)
        {
            var list = new List<KeyValuePair<string, PieceArgs>>(entries.Length);
            foreach ((string key, PieceArgs value) in entries)
            {
                list.Add(new KeyValuePair<string, PieceArgs>(key, value));
            }

            return ObjectOf(list);
        }

        /// <summary>The value of <paramref name="key"/> in an object, or null.</summary>
        public PieceArgs Get(string key)
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                if (string.Equals(_keys[i], key, StringComparison.Ordinal))
                {
                    return _items[i];
                }
            }

            return null;
        }

        /// <inheritdoc />
        public bool Equals(PieceArgs other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other == null || Kind != other.Kind || Number != other.Number || !string.Equals(Text, other.Text, StringComparison.Ordinal)
                || _items.Length != other._items.Length || _keys.Length != other._keys.Length)
            {
                return false;
            }

            for (int i = 0; i < _items.Length; i++)
            {
                if (!_items[i].Equals(other._items[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _keys.Length; i++)
            {
                if (!string.Equals(_keys[i], other._keys[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PieceArgs);

        /// <inheritdoc />
        public override int GetHashCode() => ((int)Kind * 397) ^ Number.GetHashCode() ^ _items.Length;

        /// <inheritdoc />
        public override string ToString()
        {
            switch (Kind)
            {
                case PieceArgsKind.Null:
                    return "null";
                case PieceArgsKind.Int:
                    return Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case PieceArgsKind.Bool:
                    return Number != 0 ? "true" : "false";
                case PieceArgsKind.Text:
                    return "\"" + Text + "\"";
                case PieceArgsKind.List:
                    return "[" + string.Join(", ", (IEnumerable<PieceArgs>)_items) + "]";
                default:
                    var parts = new string[_keys.Length];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        parts[i] = _keys[i] + ": " + _items[i];
                    }

                    return "{" + string.Join(", ", parts) + "}";
            }
        }

        private static PieceArgs[] CopyItems(IReadOnlyList<PieceArgs> items)
        {
            var copy = new PieceArgs[items?.Count ?? 0];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = items[i] ?? Null;
            }

            return copy;
        }
    }
}
