using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>angel-release</c> (tier 3, Magic): a wave that leaves only with a release spell (angel of death, ghost army) in
    /// its spell plan, cast as the squad leaves its gathering. Needs soldiers and the shaman with a release charge.
    /// </summary>
    public sealed class AngelReleaseTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.AngelRelease;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Strategy.Soldiers > 0 && facts.ReleaseCharge;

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
            wave.Spells = true;
            wave.NeedsRelease = true;
        }
    }
}
