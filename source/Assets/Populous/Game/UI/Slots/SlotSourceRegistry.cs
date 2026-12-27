using System;
using System.Collections.Generic;

namespace Populous.UI.Slots
{
    /// <summary>The slot sources by kind (plan F13.3): the base game registers spells, buildings and followers; mods add theirs.</summary>
    public sealed class SlotSourceRegistry
    {
        private readonly Dictionary<string, ISlotSource> _sources = new Dictionary<string, ISlotSource>(StringComparer.Ordinal);

        /// <summary>The kinds registered (for <c>HudLayoutSerializer</c> validation).</summary>
        public IReadOnlyCollection<string> Kinds => _sources.Keys;

        /// <summary>Adds <paramref name="source"/>; a kind registered twice is replaced (mods override).</summary>
        public void Register(ISlotSource source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _sources[source.Kind] = source;
        }

        /// <summary>The source of <paramref name="kind"/>, or null.</summary>
        public ISlotSource Get(string kind) => kind != null && _sources.TryGetValue(kind, out ISlotSource s) ? s : null;
    }
}
