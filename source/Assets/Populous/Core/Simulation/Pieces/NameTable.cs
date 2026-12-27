using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Interned names (cues, tags, scripts): stable indices in order of first use, which is the content order.</summary>
    public sealed class NameTable
    {
        private readonly List<string> _names = new List<string>();
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Names in index order.</summary>
        public IReadOnlyList<string> Names => _names;

        /// <summary>Names held.</summary>
        public int Count => _names.Count;

        /// <summary>The index of a name, added if new.</summary>
        public int Intern(string name)
        {
            if (!_index.TryGetValue(name, out int index))
            {
                index = _names.Count;
                _names.Add(name);
                _index.Add(name, index);
            }

            return index;
        }

        /// <summary>The index of a known name.</summary>
        public bool TryGet(string name, out int index) => _index.TryGetValue(name ?? string.Empty, out index);

        /// <summary>The name at an index, or null.</summary>
        public string NameOf(int index) => (uint)index < (uint)_names.Count ? _names[index] : null;
    }
}
