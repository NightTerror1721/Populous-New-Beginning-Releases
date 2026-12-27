using System;
using System.Collections.Generic;

namespace Populous.Formats.Constants
{
    /// <summary>
    /// Every entry of a <c>constant.dat</c>, in file order and by name (ordinal, case-sensitive). A name written twice keeps
    /// both entries in <see cref="All"/>; lookups return the <b>first</b> one, which is the value the game uses (its loader,
    /// looks each name up in the file's lines in order and stops at the first match; for example <c>CONV_SPY</c> is written as
    /// 1 and later as 4000, and the game uses 1).
    /// </summary>
    public sealed class OriginalConstantSet
    {
        private readonly OriginalConstant[] _all;
        private readonly Dictionary<string, int> _byName;

        private readonly List<string> _duplicates = new List<string>();

        /// <summary>Builds the set.</summary>
        public OriginalConstantSet(IReadOnlyList<OriginalConstant> constants)
        {
            if (constants == null)
            {
                throw new ArgumentNullException(nameof(constants));
            }

            _all = new OriginalConstant[constants.Count];
            _byName = new Dictionary<string, int>(constants.Count, StringComparer.Ordinal);
            for (int i = 0; i < constants.Count; i++)
            {
                OriginalConstant constant = constants[i];
                if (_byName.ContainsKey(constant.Name))
                {
                    if (!_duplicates.Contains(constant.Name))
                    {
                        _duplicates.Add(constant.Name);
                    }
                }
                else
                {
                    _byName.Add(constant.Name, i);
                }

                _all[i] = constant;
            }
        }

        /// <summary>Number of entries.</summary>
        public int Count => _all.Length;

        /// <summary>Names written more than once, in order of their second appearance.</summary>
        public IReadOnlyList<string> DuplicateNames => _duplicates;

        /// <summary>Every entry in file order, duplicates included.</summary>
        public IReadOnlyList<OriginalConstant> All => _all;

        /// <summary>Looks a constant up by name (without the prefix).</summary>
        public bool TryGet(string name, out OriginalConstant constant)
        {
            if (name != null && _byName.TryGetValue(name, out int index))
            {
                constant = _all[index];
                return true;
            }

            constant = default;
            return false;
        }

        /// <summary>The constant with that name.</summary>
        /// <exception cref="KeyNotFoundException">No such constant; the message names it.</exception>
        public OriginalConstant Get(string name)
        {
            if (!TryGet(name, out OriginalConstant constant))
            {
                throw new KeyNotFoundException("constant.dat has no constant " + name);
            }

            return constant;
        }
    }
}
