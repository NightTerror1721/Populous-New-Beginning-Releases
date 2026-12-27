using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>assault</c> (tier 1): the default troops-only wave when we are stronger at the target. Possible with soldiers and a
    /// target; fits by the strategist's advantage; one wave, it succeeds with the wave.
    /// </summary>
    public sealed class AssaultTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.Assault;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Soldiers > 0 && facts.Strategy.HasTarget;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Max(10, System.Math.Min(100, facts.Strategy.Advantage));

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
        public void Shape(int shape, ref WaveSpec wave) => wave.Spells = false;
    }
}
