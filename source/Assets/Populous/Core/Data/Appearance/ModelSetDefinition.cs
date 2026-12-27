using System;
using System.Collections.Generic;
using Populous.Core.Identity;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// The models a level draws its entities with (a level names its set; the original's levels pick an object bank).
    /// Each (kind, definition, variant) is bound at most once.
    /// </summary>
    public sealed class ModelSetDefinition
    {
        private readonly ModelBinding[] _bindings;

        /// <summary>A set.</summary>
        /// <exception cref="ArgumentException">Invalid id, a null binding, or the same (kind, definition, variant) twice.</exception>
        public ModelSetDefinition(string id, IReadOnlyList<ModelBinding> bindings)
        {
            Id = ModelDefinition.RequireId(id, "model set");
            if (bindings == null)
            {
                throw new ArgumentNullException(nameof(bindings));
            }

            _bindings = new ModelBinding[bindings.Count];
            var keys = new HashSet<(EntityKind, string, int)>();
            for (int i = 0; i < bindings.Count; i++)
            {
                ModelBinding binding = bindings[i] ?? throw new ArgumentException("set " + id + ": binding " + i + " is null");
                if (!keys.Add((binding.Kind, binding.DefinitionId, binding.Variant)))
                {
                    throw new ArgumentException("set " + id + ": " + binding.Kind + " " + binding.DefinitionId + " variant "
                        + binding.Variant + " is bound twice");
                }

                _bindings[i] = binding;
            }
        }

        /// <summary>"original/bank-2".</summary>
        public string Id { get; }

        /// <summary>In file order.</summary>
        public IReadOnlyList<ModelBinding> Bindings => _bindings;

        /// <summary>The binding of an exact variant, else the any-variant one, else null.</summary>
        public ModelBinding Find(EntityKind kind, string definitionId, int variant)
        {
            ModelBinding any = null;
            for (int i = 0; i < _bindings.Length; i++)
            {
                ModelBinding binding = _bindings[i];
                if (binding.Kind != kind || binding.DefinitionId != definitionId)
                {
                    continue;
                }

                if (binding.Variant == variant)
                {
                    return binding;
                }

                if (binding.Variant == ModelBinding.AnyVariant)
                {
                    any = binding;
                }
            }

            return any;
        }
    }
}
