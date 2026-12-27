using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>preacher-wall</c> (tier 2, Defensive, Faith): for <see cref="TurtleTactic.HoldTicks"/> more preachers answer
    /// threats first (preachersDefend +2) and one more approach tower is wanted (towerSites +1). Needs preachers and towers
    /// it can have. Succeeds unless two own buildings are lost meanwhile.
    /// </summary>
    public sealed class PreacherWallTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.PreacherWall;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.CanPreach && facts.CanTower;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(100, 40 + (facts.Strategy.Threat / 3));

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.WaitTicks, TurtleTactic.HoldTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => facts.OwnBuildingsLost > run.StartLost + 1; // a lost hut is not yet a failure

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Add(parameters, "preachersDefend", 2);
            TacticSettings.Add(parameters, "towerSites", 1);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
