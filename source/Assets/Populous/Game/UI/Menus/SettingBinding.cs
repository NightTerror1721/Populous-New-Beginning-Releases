using System;
using System.Collections.Generic;

namespace Populous.UI.Menus
{
    /// <summary>
    /// What widgets read and write by path (plan F13.9a): integer settings (sliders; toggles as 0 / 1), choice settings
    /// (selectors, dropdowns: option values), read-only texts (<c>message.text</c>) and row sources (<c>levels</c>). The game
    /// registers its <c>GameSettings</c> here (F13.9); a widget never touches a setting any other way. Unknown paths read as
    /// 0 / null and ignore writes.
    /// </summary>
    public sealed class SettingBinding
    {
        private readonly Dictionary<string, (Func<int> Get, Action<int> Set)> _ints = new Dictionary<string, (Func<int>, Action<int>)>(StringComparer.Ordinal);
        private readonly Dictionary<string, (Func<string> Get, Action<string> Set, Func<IReadOnlyList<string>> Options)> _choices =
            new Dictionary<string, (Func<string>, Action<string>, Func<IReadOnlyList<string>>)>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string>> _texts = new Dictionary<string, Func<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string, bool>> _textSetters = new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal);
        private readonly Dictionary<string, IMenuRows> _rows = new Dictionary<string, IMenuRows>(StringComparer.Ordinal);
        private readonly Dictionary<string, IMenuPreview> _previews = new Dictionary<string, IMenuPreview>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string, uint?>> _swatches = new Dictionary<string, Func<string, uint?>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string, MenuImage?>> _images = new Dictionary<string, Func<string, MenuImage?>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string, MenuTag?>> _tags = new Dictionary<string, Func<string, MenuTag?>>(StringComparer.Ordinal);
        private readonly Dictionary<string, IMenuDetail> _details = new Dictionary<string, IMenuDetail>(StringComparer.Ordinal);

        /// <summary>Grows on every write through the binding (views re-read).</summary>
        public int Version { get; private set; }

        /// <summary>Raised after a write: the path.</summary>
        public event Action<string> Written;

        /// <summary>Registers integer setting <paramref name="path"/>.</summary>
        public void RegisterInt(string path, Func<int> get, Action<int> set) => _ints[path] = (get, set);

        /// <summary>Registers boolean setting <paramref name="path"/> (read as 0 / 1).</summary>
        public void RegisterBool(string path, Func<bool> get, Action<bool> set) => _ints[path] = (() => get() ? 1 : 0, v => set(v != 0));

        /// <summary>Registers choice setting <paramref name="path"/>; <paramref name="options"/> lists its values when the widget does not.</summary>
        public void RegisterChoice(string path, Func<string> get, Action<string> set, Func<IReadOnlyList<string>> options = null) =>
            _choices[path] = (get, set, options);

        /// <summary>Registers read-only text <paramref name="path"/>.</summary>
        public void RegisterText(string path, Func<string> get) => _texts[path] = get;

        /// <summary>Registers text <paramref name="path"/> that a field can type: <paramref name="set"/> takes or refuses a text.</summary>
        public void RegisterText(string path, Func<string> get, Func<string, bool> set)
        {
            _texts[path] = get;
            _textSetters[path] = set;
        }

        /// <summary>Writes the text at <paramref name="path"/>; false when it has no setter or the setter refuses it.</summary>
        public bool SetText(string path, string value)
        {
            if (path == null || !_textSetters.TryGetValue(path, out Func<string, bool> set) || set == null || !set(value))
            {
                return false;
            }

            Wrote(path);
            return true;
        }

        /// <summary>Registers row source <paramref name="path"/>.</summary>
        public void RegisterRows(string path, IMenuRows rows) => _rows[path] = rows;

        /// <summary>Binds <paramref name="path"/> to a picture (a map preview).</summary>
        public void RegisterPreview(string path, IMenuPreview preview) => _previews[path] = preview;

        /// <summary>Binds <paramref name="path"/> to a detail sheet (a <c>detail</c> widget: the Load screen's selected save).</summary>
        public void RegisterDetail(string path, IMenuDetail detail) => _details[path] = detail;

        /// <summary>The detail sheet at <paramref name="path"/>, or null.</summary>
        public IMenuDetail Detail(string path) => path != null && _details.TryGetValue(path, out IMenuDetail d) ? d : null;

        /// <summary>Gives the values of choice <paramref name="path"/> colours (0xRRGGBB; null: none), shown as chips.</summary>
        public void RegisterSwatch(string path, Func<string, uint?> colourOf) => _swatches[path] = colourOf;

        /// <summary>Registers the picture of each option of choice <paramref name="path"/> (a picker draws it instead of the text).</summary>
        public void RegisterImage(string path, Func<string, MenuImage?> imageOf) => _images[path] = imageOf;

        /// <summary>Registers who holds each option of choice <paramref name="path"/> (an open list shows it by a taken option).</summary>
        public void RegisterTag(string path, Func<string, MenuTag?> tagOf) => _tags[path] = tagOf;

        /// <summary>Removes every binding under <paramref name="prefix"/> (a match that ends takes its own).</summary>
        public void RemovePrefix(string prefix)
        {
            Remove(_ints, prefix);
            Remove(_choices, prefix);
            Remove(_texts, prefix);
            Remove(_textSetters, prefix);
            Remove(_rows, prefix);
            Remove(_previews, prefix);
            Remove(_swatches, prefix);
            Remove(_images, prefix);
            Remove(_tags, prefix);
            Remove(_details, prefix);
        }

        /// <summary>True when <paramref name="path"/> is bound to anything.</summary>
        public bool Has(string path) =>
            path != null && (_ints.ContainsKey(path) || _choices.ContainsKey(path) || _texts.ContainsKey(path) || _rows.ContainsKey(path)
                || _previews.ContainsKey(path) || _details.ContainsKey(path));

        /// <summary>The integer at <paramref name="path"/>.</summary>
        public int GetInt(string path) => path != null && _ints.TryGetValue(path, out var b) ? b.Get() : 0;

        /// <summary>Writes the integer at <paramref name="path"/>.</summary>
        public void SetInt(string path, int value)
        {
            if (path != null && _ints.TryGetValue(path, out var b) && b.Set != null)
            {
                b.Set(value);
                Wrote(path);
            }
        }

        /// <summary>The choice at <paramref name="path"/>.</summary>
        public string GetChoice(string path) => path != null && _choices.TryGetValue(path, out var b) ? b.Get() : null;

        /// <summary>Writes the choice at <paramref name="path"/>.</summary>
        public void SetChoice(string path, string value)
        {
            if (path != null && _choices.TryGetValue(path, out var b) && b.Set != null)
            {
                b.Set(value);
                Wrote(path);
            }
        }

        /// <summary>The values a choice offers (null when the binding does not say).</summary>
        public IReadOnlyList<string> OptionsOf(string path) =>
            path != null && _choices.TryGetValue(path, out var b) && b.Options != null ? b.Options() : null;

        /// <summary>The text at <paramref name="path"/> (texts, then choices and integers as text), or null.</summary>
        public string GetText(string path)
        {
            if (path == null)
            {
                return null;
            }

            if (_texts.TryGetValue(path, out Func<string> t))
            {
                return t();
            }

            if (_choices.TryGetValue(path, out var c))
            {
                return c.Get();
            }

            return _ints.TryGetValue(path, out var i) ? i.Get().ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        }

        /// <summary>The rows at <paramref name="path"/>, or null.</summary>
        public IMenuRows Rows(string path) => path != null && _rows.TryGetValue(path, out IMenuRows r) ? r : null;

        /// <summary>The picture at <paramref name="path"/>, or null.</summary>
        public IMenuPreview Preview(string path) => path != null && _previews.TryGetValue(path, out IMenuPreview p) ? p : null;

        /// <summary>The colour (0xRRGGBB) value <paramref name="value"/> of choice <paramref name="path"/> shows, or null.</summary>
        public uint? SwatchOf(string path, string value) =>
            path != null && value != null && _swatches.TryGetValue(path, out Func<string, uint?> f) ? f(value) : null;

        /// <summary>Option <paramref name="value"/>'s picture, or null.</summary>
        public MenuImage? ImageOf(string path, string value) =>
            path != null && value != null && _images.TryGetValue(path, out Func<string, MenuImage?> f) ? f(value) : null;

        /// <summary>True when choice <paramref name="path"/> has pictures.</summary>
        public bool HasImages(string path) => path != null && _images.ContainsKey(path);

        /// <summary>Who holds option <paramref name="value"/>, or null.</summary>
        public MenuTag? TagOf(string path, string value) =>
            path != null && value != null && _tags.TryGetValue(path, out Func<string, MenuTag?> f) ? f(value) : null;

        private void Wrote(string path)
        {
            Version++;
            Written?.Invoke(path);
        }

        private static void Remove<T>(Dictionary<string, T> map, string prefix)
        {
            var gone = new List<string>();
            foreach (string key in map.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    gone.Add(key);
                }
            }

            foreach (string key in gone)
            {
                map.Remove(key);
            }
        }
    }
}
