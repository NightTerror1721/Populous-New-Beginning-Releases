using Populous.AI.Parameters;
using Populous.AI.Strategy;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>boom</c> (tier 1, Economic, Grow): with no threat, more huts (maxHuts +6, hutMargin +4), a higher wood band
    /// (stockHigh +30), a smaller army (soldierShare x 60 %) and one more approach tower instead. Succeeds when the people
    /// grow by half (within <see cref="GrowTicks"/>, else it expires); fails when a threat appears.
    /// </summary>
    public sealed class BoomTactic : ITactic
    {
        /// <summary>Longest wait for the growth (5 minutes).</summary>
        public const int GrowTicks = 14400;

        private const int Grown = 1;

        /// <inheritdoc />
        public TacticId Id => TacticId.Boom;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Threat < StrategistModule.AttackSeverity;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Max(10, 80 - facts.Strategy.Threat * 3);

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.WaitFor, Grown, GrowTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) =>
            condition != Grown || (long)facts.Strategy.People * 2 >= (long)run.StartPeople * 3;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => facts.Strategy.Threat >= StrategistModule.AttackSeverity;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Add(parameters, "maxHuts", 6);
            TacticSettings.Add(parameters, "hutMargin", 4);
            TacticSettings.Add(parameters, "stockHigh", 30);
            TacticSettings.Scale(parameters, "soldierShare", 60);
            TacticSettings.Add(parameters, "towerSites", 1);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
