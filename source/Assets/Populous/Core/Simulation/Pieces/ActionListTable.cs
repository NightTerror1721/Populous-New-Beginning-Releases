using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Compiled lists of action or reward uses (parameters of type <see cref="PieceParamType.Actions"/>).</summary>
    public sealed class ActionListTable
    {
        private readonly List<CompiledPiece> _items = new List<CompiledPiece>();
        private readonly List<int> _starts = new List<int>();
        private readonly List<int> _counts = new List<int>();
        private CompiledPiece[] _frozen = Array.Empty<CompiledPiece>();

        /// <summary>Lists held.</summary>
        public int Count => _starts.Count;

        /// <summary>The uses of list <paramref name="list"/>.</summary>
        public ReadOnlySpan<CompiledPiece> Uses(int list) =>
            list < 0 ? ReadOnlySpan<CompiledPiece>.Empty : new ReadOnlySpan<CompiledPiece>(_frozen, _starts[list], _counts[list]);

        /// <summary>Adds a list; returns its index.</summary>
        public int Add(IReadOnlyList<CompiledPiece> uses)
        {
            _starts.Add(_items.Count);
            _counts.Add(uses.Count);
            _items.AddRange(uses);
            _frozen = _items.ToArray();
            return _starts.Count - 1;
        }

        /// <summary>The most state words any list needs (to size scratch state).</summary>
        public int MaxStateWords()
        {
            int max = 0;
            for (int list = 0; list < _starts.Count; list++)
            {
                int words = 0;
                foreach (CompiledPiece use in Uses(list))
                {
                    words += use.StateWords;
                }

                max = Math.Max(max, words);
            }

            return max;
        }
    }
}
