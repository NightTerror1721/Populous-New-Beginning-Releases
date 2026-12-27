using System;
using System.Collections.Generic;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>One modifier of a status: a code-backed kind (plan F10.4, D14) with its percent and tags.</summary>
    public sealed class StatusModifierDefinition : IEquatable<StatusModifierDefinition>
    {
        /// <summary>Kind names, in the order of the simulation's modifier kinds.</summary>
        public static readonly string[] KindNames =
        {
            "damage", "max-health", "speed", "hidden-from-others", "rebound", "owner-override", "ghost", "immune", "no-mana", "blast",
            "toughness", "spell-shield", "not-preachable",
        };

        private readonly string[] _tags;

        /// <summary>A modifier.</summary>
        /// <exception cref="ArgumentException">Unknown kind, a negative percent or an invalid tag.</exception>
        public StatusModifierDefinition(string kind, int percent = 100, IReadOnlyList<string> tags = null)
        {
            if (Array.IndexOf(KindNames, kind) < 0)
            {
                throw new ArgumentException("unknown status modifier \"" + kind + "\"");
            }

            Kind = kind;
            Percent = DefinitionId.NotNegative(percent, kind, "percent");
            _tags = SpellDefinition.Ids(tags, "modifier " + kind, "tags");
        }

        /// <summary>One of <see cref="KindNames"/>.</summary>
        public string Kind { get; }

        /// <summary>Percent for the scaling kinds (100 = no change).</summary>
        public int Percent { get; }

        /// <summary>Spell tags for the rebound and immune kinds.</summary>
        public IReadOnlyList<string> Tags => _tags;

        /// <inheritdoc />
        public bool Equals(StatusModifierDefinition other) =>
            other != null && Kind == other.Kind && Percent == other.Percent && SpellDefinition.Same(_tags, other._tags);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as StatusModifierDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Kind) ^ Percent;
    }
}
