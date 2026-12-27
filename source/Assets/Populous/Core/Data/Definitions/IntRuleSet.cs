using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A named list of whole-number rules (plan F8: wait, worship, wander, wild): one key per value, every value 0 or
    /// more, read and written by key so a file may give only some of them (the others keep the original's numbers).
    /// </summary>
    public abstract class IntRuleSet : IEquatable<IntRuleSet>
    {
        private readonly string[] _keys;
        private readonly int[] _values;

        /// <summary>Rules named <paramref name="section"/> with <paramref name="values"/> for <paramref name="keys"/>.</summary>
        /// <exception cref="ArgumentException">A count that does not match the keys or a negative value.</exception>
        protected IntRuleSet(string section, string[] keys, IReadOnlyList<int> values)
        {
            Section = section ?? throw new ArgumentNullException(nameof(section));
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
            if (values == null || values.Count != keys.Length)
            {
                throw new ArgumentException(section + ": " + keys.Length + " values expected");
            }

            _values = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                _values[i] = DefinitionId.NotNegative(values[i], section, keys[i]);
            }
        }

        /// <summary>The section's name in the file (<c>behaviour.wild</c>).</summary>
        public string Section { get; }

        /// <summary>The keys, in file order.</summary>
        public IReadOnlyList<string> Keys => _keys;

        /// <summary>The values, in key order.</summary>
        public IReadOnlyList<int> Values => _values;

        /// <summary>The value of key <paramref name="index"/>.</summary>
        protected int Value(int index) => _values[index];

        /// <inheritdoc />
        public bool Equals(IntRuleSet other)
        {
            if (other == null || other.GetType() != GetType() || other._values.Length != _values.Length)
            {
                return false;
            }

            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] != other._values[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as IntRuleSet);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            int hash = _values.Length;
            foreach (int v in _values)
            {
                hash = unchecked((hash * 31) + v);
            }

            return hash;
        }
    }
}
