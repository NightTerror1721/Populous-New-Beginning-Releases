using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>siege-magic</c> (tier 2, SpellLed): the shaman with a charged opener (volcano, firestorm, earthquake… any spell
    /// whose AI role is Opener) and a small clean-up band (at most <see cref="MaxBand"/>). The wave leaves only with an
    /// opener worth its mana planned on the target; the squad holds outside its danger zone until the cast.
    /// </summary>
    public sealed class SiegeMagicTactic : ITactic
    {
        /// <summary>Most people in the clean-up band.</summary>
        public const int MaxBand = 8;

        /// <inheritdoc />
        public TacticId Id => TacticId.SiegeMagic;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.OpenerCharge;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 85;

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.Wave, 0, TacticsModule.WaveWaitTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
            wave.MaxCount = MaxBand;
            wave.FillBraves = true;
            wave.Spells = true;
            wave.NeedsOpener = true;
        }
    }
}
