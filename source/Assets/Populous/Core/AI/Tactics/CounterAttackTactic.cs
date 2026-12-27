using Populous.AI.Parameters;
using Populous.AI.Strategy;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>counter-attack</c> (tier 1): once an attack on us is over and the reaction is CounterAttack, strike the attacker at
    /// once (no wave interval) with what is left, spells included. Not while another attack is on (threat from
    /// <see cref="StrategistModule.AttackSeverity"/>).
    /// </summary>
    public sealed class CounterAttackTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.CounterAttack;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) =>
            facts.Strategy.Reacting && facts.Strategy.Reaction == AttackReaction.CounterAttack && facts.TargetIsAttacker && facts.Strategy.Soldiers > 0
            && facts.Strategy.Threat < StrategistModule.AttackSeverity;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 90;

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
            wave.Now = true;
            wave.Spells = true;
        }
    }
}
