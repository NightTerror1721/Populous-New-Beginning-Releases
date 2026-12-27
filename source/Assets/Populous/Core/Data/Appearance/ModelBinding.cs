using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// Which models an entity definition is drawn with: (kind, definition id, variant) → one or more choices, each a model
    /// for every tribe layer. A choice of one model serves every owner; a choice of <see cref="TribeLayers"/> models gives
    /// owner layer 0 … 3 its own, and one of <see cref="StyleLayers"/> also the new building styles' layers 4 … 7 (a layer past
    /// a choice's models wraps onto them). Several choices = the original
    /// picks one per thing (huts); the view picks one from the position, so the same hut always looks the same.
    /// </summary>
    public sealed class ModelBinding
    {
        /// <summary>Tribe layers of a per-owner choice.</summary>
        public const int TribeLayers = 4;

        /// <summary>Owner layers of a building choice with the new styles 5-8 (layers 4 … 7).</summary>
        public const int StyleLayers = 8;

        /// <summary>Variant of a binding that serves every variant.</summary>
        public const int AnyVariant = -1;

        private readonly string[][] _choices;

        /// <summary>A binding.</summary>
        /// <exception cref="ArgumentException">No kind, invalid ids, no choices, or a choice that is not 1, 4 or 8 models.</exception>
        public ModelBinding(EntityKind kind, string definitionId, int variant, IReadOnlyList<IReadOnlyList<string>> choices)
            : this(kind, definitionId, variant, choices, ModelChoiceRule.Cell)
        {
        }

        /// <summary>A binding whose choice follows <paramref name="choose"/>.</summary>
        /// <exception cref="ArgumentException">No kind, invalid ids, no choices, or a choice that is not 1, 4 or 8 models.</exception>
        public ModelBinding(EntityKind kind, string definitionId, int variant, IReadOnlyList<IReadOnlyList<string>> choices, ModelChoiceRule choose)
            : this(kind, definitionId, variant, choices, choose, ModelFlamePhase.Shared)
        {
        }

        /// <summary>A binding whose choice follows <paramref name="choose"/> and whose flames start as <paramref name="flamePhase"/> says.</summary>
        /// <exception cref="ArgumentException">No kind, invalid ids, no choices, a choice that is not 1, 4 or 8 models, or an unknown rule.</exception>
        public ModelBinding(EntityKind kind, string definitionId, int variant, IReadOnlyList<IReadOnlyList<string>> choices, ModelChoiceRule choose,
            ModelFlamePhase flamePhase)
            : this(kind, definitionId, variant, choices, choose, flamePhase, null)
        {
        }

        /// <summary>A binding as above whose entities are worship sites drawn as <paramref name="site"/> says (null: none).</summary>
        /// <exception cref="ArgumentException">No kind, invalid ids, no choices, a choice that is not 1, 4 or 8 models, an unknown rule,
        /// or the site rule without a site look.</exception>
        public ModelBinding(EntityKind kind, string definitionId, int variant, IReadOnlyList<IReadOnlyList<string>> choices, ModelChoiceRule choose,
            ModelFlamePhase flamePhase, SiteLookDefinition site)
        {
            if (choose != ModelChoiceRule.Cell && choose != ModelChoiceRule.Position && choose != ModelChoiceRule.Pose && choose != ModelChoiceRule.Site)
            {
                throw new ArgumentException("unknown choice rule " + (int)choose);
            }

            if (flamePhase != ModelFlamePhase.Shared && flamePhase != ModelFlamePhase.PerEntity)
            {
                throw new ArgumentException("unknown flame phase " + (int)flamePhase);
            }

            if (choose == ModelChoiceRule.Site && site == null)
            {
                throw new ArgumentException(definitionId + ": the site choice rule needs a site look");
            }

            Choose = choose;
            FlamePhase = flamePhase;
            Site = site;
            if (kind == EntityKind.None)
            {
                throw new ArgumentException("a model binding needs an entity kind");
            }

            if (variant < AnyVariant)
            {
                throw new ArgumentException("variant must be -1 (any) or more, got " + variant);
            }

            Kind = kind;
            DefinitionId = Populous.Data.Definitions.DefinitionId.Require(definitionId, "definition");
            Variant = variant;
            if (choices == null || choices.Count == 0)
            {
                throw new ArgumentException(definitionId + ": a model binding needs at least one choice");
            }

            _choices = new string[choices.Count][];
            for (int i = 0; i < choices.Count; i++)
            {
                IReadOnlyList<string> layers = choices[i];
                if (layers == null || (layers.Count != 1 && layers.Count != TribeLayers && layers.Count != StyleLayers))
                {
                    throw new ArgumentException(definitionId + ": choice " + i + " must have 1, " + TribeLayers + " or " + StyleLayers + " models");
                }

                _choices[i] = new string[layers.Count];
                for (int l = 0; l < layers.Count; l++)
                {
                    _choices[i][l] = ModelDefinition.RequireId(layers[l], "model");
                }
            }
        }

        /// <summary>Kind of the entities it draws.</summary>
        public EntityKind Kind { get; }

        /// <summary>Definition id ("tree-1", "hut").</summary>
        public string DefinitionId { get; }

        /// <summary>The variant it draws, or <see cref="AnyVariant"/>.</summary>
        public int Variant { get; }

        /// <summary>How the view picks a choice.</summary>
        public ModelChoiceRule Choose { get; }

        /// <summary>Where the animated flame faces of its entities start (shared by default; the fire scenery's is per entity).</summary>
        public ModelFlamePhase FlamePhase { get; }

        /// <summary>How a worship site shows its state (null: not a site look).</summary>
        public SiteLookDefinition Site { get; }

        /// <summary>Number of choices.</summary>
        public int ChoiceCount => _choices.Length;

        /// <summary>Models of a choice: 1 (every owner), <see cref="TribeLayers"/> or <see cref="StyleLayers"/>.</summary>
        public IReadOnlyList<string> Choice(int index) => _choices[index];

        /// <summary>The model of a choice for an owner layer (0 … 7; past the choice's models it wraps).</summary>
        public string ModelFor(int choice, int layer)
        {
            string[] layers = _choices[choice];
            return layers.Length == 1 ? layers[0] : layers[(int)((uint)layer % (uint)layers.Length)];
        }
    }
}
