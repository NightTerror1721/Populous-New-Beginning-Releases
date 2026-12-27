using System;
using System.Collections.Generic;

namespace Populous.Formats.Audio
{
    /// <summary>
    /// The 1.5's <c>Sound/sounds.txt</c>: one <c>KEY: file file …</c> line per sound event or music category, <c>#</c>
    /// comments. Keys are kept as written (see <see cref="OriginalSoundNames.Canonical"/>); a key with no files is kept with an
    /// empty list.
    /// </summary>
    public sealed class SoundEventList
    {
        private readonly Dictionary<string, string[]> _files = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly List<string> _keys = new List<string>();

        /// <summary>Keys in file order (a repeated key keeps its first place and its last list).</summary>
        public IReadOnlyList<string> Keys => _keys;

        /// <summary>The files of <paramref name="key"/>.</summary>
        public bool TryGet(string key, out IReadOnlyList<string> files)
        {
            bool found = _files.TryGetValue(key ?? string.Empty, out string[] list);
            files = list;
            return found;
        }

        /// <summary>Parses the text of the file.</summary>
        public static SoundEventList Parse(string text)
        {
            var list = new SoundEventList();
            string[] lines = (text ?? string.Empty).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int hash = line.IndexOf('#');
                if (hash >= 0)
                {
                    line = line.Substring(0, hash);
                }

                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, colon).Trim();
                if (key.Length == 0)
                {
                    continue;
                }

                string[] files = line.Substring(colon + 1).Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (!list._files.ContainsKey(key))
                {
                    list._keys.Add(key);
                }

                list._files[key] = files;
            }

            return list;
        }
    }
}
