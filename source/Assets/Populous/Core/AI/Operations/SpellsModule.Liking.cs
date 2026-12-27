#nullable enable
using System;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The spells a character likes (<c>spells</c> in <c>characters.json</c>): wherever the AI chooses among spells by what
    /// they are worth, that worth is multiplied by the weight: what it charges with nothing asked for, the opener, the release
    /// spells and buffs of a wave, the casts by the way and those the shaman empties on a base. 0 = never by its own will: it
    /// neither charges nor casts it but for what another manager asks of it (a land bridge). Her life goes first: in
    /// self-defence she casts what does most.
    /// </summary>
    public sealed partial class SpellsModule
    {
        private const int TopSiegeRank = 2;

        private readonly int[] _weights;     // by spell, worked out again when the character changes
        private AiCharacter? _weightsOf;
        private bool _hasWeights;

        /// <summary>How much the tribe likes <paramref name="spell"/>, percent; <see cref="AiSpellWeight.Neutral"/> as any other.</summary>
        public int WeightOf(in AiContext context, int spell)
        {
            if (!_hasWeights || !ReferenceEquals(_weightsOf, _ai.Character))
            {
                ReadWeights(context.View);
            }

            return _weights[spell];
        }

        private void ReadWeights(IWorldView view)
        {
            Array.Fill(_weights, AiSpellWeight.Neutral);
            _weightsOf = _ai.Character;
            _hasWeights = true;
            for (int spell = 0; _weightsOf != null && spell < _weights.Length; spell++)
            {
                _weights[spell] = _weightsOf.SpellWeight(view.Definitions.Source.Spells[spell].Id);
            }
        }

        // `value` as the tribe sees it.
        private long Liked(in AiContext context, int spell, long value) => value * WeightOf(context, spell) / AiSpellWeight.Neutral;

        // How soon a spell is charged to raze a base: SiegeRank, one more when liked twice as much as others and one less when half as much.
        private int LikedRank(in AiContext context, int spell)
        {
            int weight = WeightOf(context, spell);
            int rank = SiegeRank(spell);
            if (weight >= 2 * AiSpellWeight.Neutral)
            {
                return Math.Min(TopSiegeRank, rank + 1);
            }

            return weight <= AiSpellWeight.Neutral / 2 ? Math.Max(0, rank - 1) : rank;
        }
    }
}
