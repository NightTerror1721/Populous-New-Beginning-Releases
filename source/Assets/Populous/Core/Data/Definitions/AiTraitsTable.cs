using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>ai</c> blocks of a set of definitions, by kind and id (plan F15.3). In the files each block sits inside its
    /// definition; here they are kept apart so the definitions stay what the rules need.
    /// </summary>
    public sealed class AiTraitsTable : IEquatable<AiTraitsTable>
    {
        /// <summary>No blocks.</summary>
        public static readonly AiTraitsTable Empty = new AiTraitsTable();

        private const int KindCount = 4;
        private readonly Dictionary<string, AiTraits>[] _byKind = new Dictionary<string, AiTraits>[KindCount];

        /// <summary>A table with no blocks; add them with <see cref="Set"/> before it is shared.</summary>
        public AiTraitsTable()
        {
            for (int i = 0; i < KindCount; i++)
            {
                _byKind[i] = new Dictionary<string, AiTraits>(StringComparer.Ordinal);
            }
        }

        /// <summary>Blocks given.</summary>
        public int Count => _byKind[0].Count + _byKind[1].Count + _byKind[2].Count + _byKind[3].Count;

        /// <summary>
        /// Gives <paramref name="id"/> of <paramref name="kind"/> its block. An empty block removes it: content whose block says
        /// nothing is the same as content without one (the AI ignores it). Blocks of ids absent from the definitions are not written back.
        /// </summary>
        /// <exception cref="InvalidOperationException">On <see cref="Empty"/>.</exception>
        public AiTraitsTable Set(AiContentKind kind, string id, AiTraits traits)
        {
            if (ReferenceEquals(this, Empty))
            {
                throw new InvalidOperationException("The shared empty table cannot change.");
            }

            DefinitionId.Require(id, "definition");
            if (traits == null || traits.IsEmpty)
            {
                _byKind[(int)kind].Remove(id);
            }
            else
            {
                _byKind[(int)kind][id] = traits;
            }

            return this;
        }

        /// <summary>The block of <paramref name="id"/>; <see cref="AiTraits.None"/> when it has none.</summary>
        public AiTraits For(AiContentKind kind, string id) =>
            id != null && _byKind[(int)kind].TryGetValue(id, out AiTraits traits) ? traits : AiTraits.None;

        /// <summary>Whether <paramref name="id"/> has a block.</summary>
        public bool Has(AiContentKind kind, string id) => id != null && _byKind[(int)kind].ContainsKey(id);

        /// <inheritdoc />
        public bool Equals(AiTraitsTable other)
        {
            if (other == null)
            {
                return false;
            }

            for (int k = 0; k < KindCount; k++)
            {
                if (_byKind[k].Count != other._byKind[k].Count)
                {
                    return false;
                }

                foreach (KeyValuePair<string, AiTraits> pair in _byKind[k])
                {
                    if (!other._byKind[k].TryGetValue(pair.Key, out AiTraits theirs) || !pair.Value.Equals(theirs))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as AiTraitsTable);

        /// <inheritdoc />
        public override int GetHashCode() => Count;
    }
}
