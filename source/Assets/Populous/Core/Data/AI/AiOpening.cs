using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>An opening template (<c>openings.json</c>, plan F15.6b): made for <see cref="Tags"/>, run step by step.</summary>
    public sealed class AiOpening
    {
        /// <summary>A template.</summary>
        public AiOpening(string id, AiOpeningTags tags, IReadOnlyList<AiOpeningStep> steps, string doc = null, int style = 0)
        {
            if (style < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(style));
            }

            Style = style;
            Id = id ?? string.Empty;
            Doc = doc ?? string.Empty;
            Tags = tags;
            Steps = steps ?? Array.Empty<AiOpeningStep>();
        }

        /// <summary>Id.</summary>
        public string Id { get; }

        /// <summary>What it is for (designers' note).</summary>
        public string Doc { get; }

        /// <summary>The facts it needs (all of them).</summary>
        public AiOpeningTags Tags { get; }

        /// <summary>Its style: 0 = none (picked by the map facts), k = the catalog's style k (1-based, <see cref="AiOpeningCatalog.StyleAt"/>),
        /// picked only when <c>openingStyle</c> asks for it (league gene, self-play L5).</summary>
        public int Style { get; }

        /// <summary>Steps in order.</summary>
        public IReadOnlyList<AiOpeningStep> Steps { get; }
    }
}
