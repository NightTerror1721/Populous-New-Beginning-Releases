using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary><c>tribes.json</c>: one appearance per tribe, each tribe at most once.</summary>
    public sealed class TribesAppearance
    {
        private readonly TribeAppearanceDefinition[] _tribes;

        /// <summary>The tribes' appearances.</summary>
        /// <exception cref="ArgumentException">A null entry or a tribe listed twice.</exception>
        public TribesAppearance(IReadOnlyList<TribeAppearanceDefinition> tribes)
        {
            if (tribes == null)
            {
                throw new ArgumentNullException(nameof(tribes));
            }

            _tribes = new TribeAppearanceDefinition[tribes.Count];
            var seen = new HashSet<int>();
            for (int i = 0; i < tribes.Count; i++)
            {
                _tribes[i] = tribes[i] ?? throw new ArgumentException("tribe appearance " + i + " is null");
                if (!seen.Add(tribes[i].Tribe.Raw))
                {
                    throw new ArgumentException("tribe " + tribes[i].Tribe.Raw + " is listed twice");
                }
            }
        }

        /// <summary>In file order.</summary>
        public IReadOnlyList<TribeAppearanceDefinition> Tribes => _tribes;
    }
}
