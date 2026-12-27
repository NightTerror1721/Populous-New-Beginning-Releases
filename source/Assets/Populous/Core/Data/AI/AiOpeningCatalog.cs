using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>The opening templates (<c>Content/AI/openings.json</c>, plan F15.6b), in file order.</summary>
    public sealed class AiOpeningCatalog
    {
        /// <summary>No templates: the AI plays without an opening.</summary>
        public static readonly AiOpeningCatalog Empty = new AiOpeningCatalog(Array.Empty<AiOpening>());

        private readonly AiOpening[] _openings;
        private readonly string[] _styles;

        /// <summary>A catalog of <paramref name="openings"/> with the named <paramref name="styles"/> (style k = styles[k - 1]).</summary>
        public AiOpeningCatalog(IReadOnlyList<AiOpening> openings, IReadOnlyList<string> styles = null)
        {
            if (openings == null)
            {
                throw new ArgumentNullException(nameof(openings));
            }

            _openings = new AiOpening[openings.Count];
            for (int i = 0; i < _openings.Length; i++)
            {
                _openings[i] = openings[i] ?? throw new ArgumentException("null opening", nameof(openings));
            }

            _styles = new string[styles?.Count ?? 0];
            for (int i = 0; i < _styles.Length; i++)
            {
                _styles[i] = styles[i] ?? throw new ArgumentException("null style", nameof(styles));
            }

            for (int i = 0; i < _openings.Length; i++)
            {
                if (_openings[i].Style > _styles.Length)
                {
                    throw new ArgumentException("opening " + _openings[i].Id + " has style " + _openings[i].Style + " of " + _styles.Length, nameof(openings));
                }
            }
        }

        /// <summary>Number of named styles.</summary>
        public int StyleCount => _styles.Length;

        /// <summary>The name of style <paramref name="style"/> (1-based, as <c>openingStyle</c> and <see cref="AiOpening.Style"/> count).</summary>
        public string StyleAt(int style) => _styles[style - 1];

        /// <summary>Number of templates.</summary>
        public int Count => _openings.Length;

        /// <summary>Template <paramref name="index"/>.</summary>
        public AiOpening this[int index] => _openings[index];
    }
}
