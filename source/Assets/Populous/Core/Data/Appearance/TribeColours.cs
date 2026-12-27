using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>The tribe colours (<c>colours.json</c>) in file order, found by id (plan F19.4).</summary>
    public sealed class TribeColours
    {
        private readonly TribeColourDefinition[] _colours;
        private readonly Dictionary<string, TribeColourDefinition> _byId;

        /// <summary>The colours.</summary>
        /// <exception cref="ArgumentException">A null entry or an id listed twice.</exception>
        public TribeColours(IReadOnlyList<TribeColourDefinition> colours)
        {
            if (colours == null)
            {
                throw new ArgumentNullException(nameof(colours));
            }

            _colours = new TribeColourDefinition[colours.Count];
            _byId = new Dictionary<string, TribeColourDefinition>(colours.Count, StringComparer.Ordinal);
            for (int i = 0; i < colours.Count; i++)
            {
                TribeColourDefinition colour = colours[i] ?? throw new ArgumentException("colour " + i + " is null");
                if (_byId.ContainsKey(colour.Id))
                {
                    throw new ArgumentException("colour " + colour.Id + " is listed twice");
                }

                _colours[i] = colour;
                _byId.Add(colour.Id, colour);
            }
        }

        /// <summary>Number of colours.</summary>
        public int Count => _colours.Length;

        /// <summary>A colour in file order.</summary>
        public TribeColourDefinition this[int index] => _colours[index];

        /// <summary>The colour with id <paramref name="id"/>.</summary>
        public bool TryGet(string id, out TribeColourDefinition colour)
        {
            colour = null;
            return id != null && _byId.TryGetValue(id, out colour);
        }
    }
}
