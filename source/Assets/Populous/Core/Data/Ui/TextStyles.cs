using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// The named colours of rich texts (<c>Content/Ui/textStyles.json</c>, plan F13.11.6): <c>&lt;c=gold&gt;</c> in a message or
    /// tooltip takes <c>gold</c> from here. Names are case-insensitive; mods add or replace names.
    /// </summary>
    public sealed class TextStyles
    {
        private readonly List<(string Name, uint Rgb)> _colours;
        private readonly Dictionary<string, uint> _byName;

        /// <summary>Styles of <paramref name="colours"/> (name, 0xRRGGBB), in order; a later name replaces an earlier one.</summary>
        public TextStyles(IEnumerable<(string Name, uint Rgb)> colours)
        {
            _colours = new List<(string, uint)>();
            _byName = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            if (colours == null)
            {
                return;
            }

            foreach ((string name, uint rgb) in colours)
            {
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                if (_byName.ContainsKey(name))
                {
                    _colours.RemoveAll(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                }

                _byName[name] = rgb & 0xFFFFFF;
                _colours.Add((name, rgb & 0xFFFFFF));
            }
        }

        /// <summary>No named colours.</summary>
        public static TextStyles Empty => new TextStyles(null);

        /// <summary>The colours in order.</summary>
        public IReadOnlyList<(string Name, uint Rgb)> Colours => _colours;

        /// <summary>The colour named <paramref name="name"/>.</summary>
        public bool TryColour(string name, out uint rgb)
        {
            rgb = 0;
            return name != null && _byName.TryGetValue(name, out rgb);
        }
    }
}
