using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>The compiled selectors of a match, by index.</summary>
    public sealed class SelectorTable
    {
        private readonly List<SelectorSpec> _specs = new List<SelectorSpec>();

        /// <summary>Selectors held.</summary>
        public int Count => _specs.Count;

        /// <summary>Selector <paramref name="index"/>.</summary>
        public SelectorSpec this[int index] => _specs[index];

        /// <summary>Adds a selector; returns its index.</summary>
        public int Add(in SelectorSpec spec)
        {
            _specs.Add(spec);
            return _specs.Count - 1;
        }

        /// <summary>
        /// The largest area any selector covers, in cells per side, to size buffers: a disc's radius in cells (and 2 more), a
        /// spiral's rings (its size counts cells, <see cref="MapSpiral.RingsFor"/>), any other shape's size.
        /// </summary>
        public int MaxCellsPerSide()
        {
            int max = 1;
            foreach (SelectorSpec spec in _specs)
            {
                int cells = spec.Shape switch
                {
                    SelectorShape.Disc => (spec.Size / 512) + 2,
                    SelectorShape.Spiral => MapSpiral.RingsFor(spec.Size),
                    _ => spec.Size,
                };
                max = Math.Max(max, (2 * cells) + 1);
            }

            return max;
        }
    }
}
