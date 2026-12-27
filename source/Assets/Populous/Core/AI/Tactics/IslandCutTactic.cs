using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>island-cut</c> (tier 3, Defensive, Terrain): against a target with more known soldiers than ours, cuts 100 on the
    /// Tactic layer for <see cref="RunTicks"/>: the Terrain manager erodes a fragile neck towards an enemy as strong as us
    /// (its own rule keeps own buildings joined). Needs a cutting spell.
    /// </summary>
    public sealed class IslandCutTactic : ITactic
    {
        /// <summary>How long it runs (3 minutes).</summary>
        public const int RunTicks = 48 * 180;

        /// <inheritdoc />
        public TacticId Id => TacticId.IslandCut;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.CanCut && facts.TargetSoldiers > facts.Strategy.Soldiers;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(90, 40 + facts.Strategy.Threat);

        /// <inheritdoc />
        public void Plan(TacticPlan plan)
        {
            plan.Add(TacticStepKind.WaitTicks, RunTicks);
        }

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Set(parameters, "cuts", 100);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
