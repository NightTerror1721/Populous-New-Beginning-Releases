using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>terrain-sabotage</c> (tier 4, Terrain): swamps on the enemy's foot approaches for <see cref="RunTicks"/> (swamps
    /// 100 on the Tactic layer: the Terrain manager wants a charge and casts). Needs a swamp spell. Erosion under their
    /// buildings, flattening their hill towers and earthquakes on a spread base wait for those terrain uses.
    /// </summary>
    public sealed class TerrainSabotageTactic : ITactic
    {
        /// <summary>How long it runs (3 minutes).</summary>
        public const int RunTicks = 48 * 180;

        /// <inheritdoc />
        public TacticId Id => TacticId.TerrainSabotage;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.CanSwamp;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 50;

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
            TacticSettings.Set(parameters, "swamps", 100);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
