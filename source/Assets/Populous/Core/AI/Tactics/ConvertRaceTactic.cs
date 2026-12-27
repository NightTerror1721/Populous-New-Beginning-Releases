using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>convert-race</c> (tier 1, Faith): while wild people are left and the tribe can convert, conversion and worship
    /// reach further and take more risk (convertWild and worship on, convertRadius +12, worshipRisk +20). Only while Economy
    /// needs people (early game or after losses; strategy bible O1/M2: wildmen far away are always left on a big map, and
    /// the race held a tactic slot all game long). Succeeds when no wild people are left or people are no longer needed (the
    /// early game is over: not a failure of the race), within <see cref="RaceTicks"/>, else it expires.
    /// </summary>
    public sealed class ConvertRaceTactic : ITactic
    {
        /// <summary>Longest race (5 minutes).</summary>
        public const int RaceTicks = 14400;

        private const int NoWild = 1;

        /// <inheritdoc />
        public TacticId Id => TacticId.ConvertRace;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Wild > 0 && facts.Strategy.CanConvert && facts.NeedsPeople;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 50 + System.Math.Min(50, facts.Strategy.Wild * 5);

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.WaitFor, NoWild, RaceTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => condition != NoWild || facts.Strategy.Wild == 0 || !facts.NeedsPeople;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Set(parameters, "convertWild", 1);
            TacticSettings.Set(parameters, "worship", 1);
            TacticSettings.Add(parameters, "convertRadius", 12);
            TacticSettings.Add(parameters, "worshipRisk", 20);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
        }
    }
}
