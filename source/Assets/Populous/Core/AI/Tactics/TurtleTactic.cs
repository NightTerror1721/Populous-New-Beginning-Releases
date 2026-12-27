using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>turtle</c> (tier 1, Defensive): for <see cref="HoldTicks"/> the defence plan grows (towerSites +2, patrols +1,
    /// settlementGuards +1, reserveCharges +1). Needs towers it can build; fits more under threat. Succeeds when no own
    /// building is lost in that time, fails at the first loss.
    /// </summary>
    public sealed class TurtleTactic : ITactic
    {
        /// <summary>How long it holds (3 minutes).</summary>
        public const int HoldTicks = 8640;

        /// <inheritdoc />
        public TacticId Id => TacticId.Turtle;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.CanTower;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(100, 40 + (facts.Strategy.Threat / 2));

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.WaitTicks, HoldTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => facts.OwnBuildingsLost > run.StartLost;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Add(parameters, "towerSites", 2);
            TacticSettings.Add(parameters, "patrols", 1);
            TacticSettings.Add(parameters, "settlementGuards", 1);
            TacticSettings.Add(parameters, "reserveCharges", 1);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
