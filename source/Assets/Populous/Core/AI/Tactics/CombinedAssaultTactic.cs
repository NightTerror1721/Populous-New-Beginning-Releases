using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>combined-assault</c> (tier 2): an assault with the shaman and a spell plan (opener, support, buffs). Possible with
    /// soldiers, a target and a charged attack spell; fits best in a close fight (advantage near 55), never under 30.
    /// </summary>
    public sealed class CombinedAssaultTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.CombinedAssault;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Soldiers > 0 && facts.Strategy.HasTarget && facts.AttackCharge;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Max(30, 100 - (2 * System.Math.Abs(facts.Strategy.Advantage - 55)));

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
        public void Shape(int shape, ref WaveSpec wave) => wave.Spells = true;
    }
}
