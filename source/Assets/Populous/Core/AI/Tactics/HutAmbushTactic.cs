using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>hut-ambush</c> (tier 2, Defensive): for <see cref="TurtleTactic.HoldTicks"/> idle soldiers hide in huts
    /// (housedSoldiers 3 = Ambush) and come out on the attackers. Needs soldiers; fits more under threat. Succeeds unless
    /// two own buildings are lost meanwhile.
    /// </summary>
    public sealed class HutAmbushTactic : ITactic
    {
        /// <summary><c>housedSoldiers</c> value Ambush.</summary>
        public const int Ambush = 3;

        /// <inheritdoc />
        public TacticId Id => TacticId.HutAmbush;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Soldiers >= 2;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(100, 40 + (facts.Strategy.Threat / 2));

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.WaitTicks, TurtleTactic.HoldTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => facts.OwnBuildingsLost > run.StartLost + 1; // a lost hut is not yet a failure

        /// <inheritdoc />
        public void Apply(AiParameters parameters) => TacticSettings.Set(parameters, "housedSoldiers", Ambush);

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
