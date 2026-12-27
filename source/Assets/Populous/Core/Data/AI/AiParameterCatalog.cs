using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// Every AI parameter, in file order (plan F15.2). The order gives each parameter its index, which the AI uses at run
    /// time (ids are resolved once, never per tick). Mods may append parameters; ids are unique.
    /// </summary>
    public sealed class AiParameterCatalog
    {
        private readonly AiParameterDefinition[] _parameters;
        private readonly Dictionary<string, int> _index;

        /// <summary>Creates the catalog.</summary>
        /// <exception cref="ArgumentException">Two parameters share an id.</exception>
        public AiParameterCatalog(IReadOnlyList<AiParameterDefinition> parameters)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }

            _parameters = new AiParameterDefinition[parameters.Count];
            _index = new Dictionary<string, int>(parameters.Count, StringComparer.Ordinal);
            for (int i = 0; i < _parameters.Length; i++)
            {
                AiParameterDefinition parameter = parameters[i] ?? throw new ArgumentException("null parameter at " + i, nameof(parameters));
                if (_index.ContainsKey(parameter.Id))
                {
                    throw new ArgumentException("duplicate AI parameter \"" + parameter.Id + "\"", nameof(parameters));
                }

                _index.Add(parameter.Id, i);
                _parameters[i] = parameter;
            }
        }

        /// <summary>Number of parameters.</summary>
        public int Count => _parameters.Length;

        /// <summary>The parameter at <paramref name="index"/>.</summary>
        public AiParameterDefinition this[int index] => _parameters[index];

        /// <summary>Index of <paramref name="id"/>, or -1.</summary>
        public int IndexOf(string id) => id != null && _index.TryGetValue(id, out int index) ? index : -1;

        /// <summary>Index of <paramref name="id"/>.</summary>
        /// <exception cref="KeyNotFoundException">No such parameter (the content is older than the code).</exception>
        public int Require(string id)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                throw new KeyNotFoundException("AI parameter \"" + id + "\" is missing from Content/AI/parameters.json");
            }

            return index;
        }
    }
}
