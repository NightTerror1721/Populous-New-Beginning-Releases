using System;
using System.Collections.Generic;
using System.Globalization;

namespace Populous.Conversion.Texts
{
    /// <summary>
    /// Our own wording of the original's strings the game uses, by language: Spanish for a copy without it, and the few strings
    /// only the 1.5 added. Written as the original writes them (<c>{}</c> left button, <c>|}</c> right button, <c>%d</c>), one
    /// <c>number TAB text</c> a line; <c>#</c> starts a comment.
    /// </summary>
    public sealed class OwnTexts
    {
        /// <summary>No texts.</summary>
        public static readonly OwnTexts None = new OwnTexts(new Dictionary<string, string>());

        private static readonly IReadOnlyDictionary<int, string> Nothing = new Dictionary<int, string>();

        private readonly Dictionary<string, IReadOnlyDictionary<int, string>> _languages = new Dictionary<string, IReadOnlyDictionary<int, string>>();

        /// <summary>The texts of <paramref name="files"/>: language code → content.</summary>
        /// <exception cref="FormatException">A line has no number, no tab, or a number seen before.</exception>
        public OwnTexts(IReadOnlyDictionary<string, string> files)
        {
            foreach (KeyValuePair<string, string> file in files)
            {
                _languages[file.Key] = Parse(file.Key, file.Value);
            }
        }

        /// <summary>The strings of language <paramref name="code"/> by number; empty when we have none.</summary>
        public IReadOnlyDictionary<int, string> Of(string code) =>
            _languages.TryGetValue(code, out IReadOnlyDictionary<int, string> texts) ? texts : Nothing;

        private static Dictionary<int, string> Parse(string code, string content)
        {
            var texts = new Dictionary<int, string>();
            string[] lines = content.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                int tab = line.IndexOf('\t');
                if (tab <= 0 || !int.TryParse(line.Substring(0, tab), NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                    || id > ushort.MaxValue || !texts.TryAdd(id, line.Substring(tab + 1)))
                {
                    throw new FormatException("texts " + code + ", line " + (i + 1) + ": needs a new number, a tab and a text");
                }
            }

            return texts;
        }
    }
}
