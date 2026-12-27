using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>rush</c> (tier 1, once a match): in the first 5 minutes, against a target with no known towers, wait (up to 1 minute)
    /// for <see cref="Warriors"/> warriors, then send at most <see cref="MaxBand"/> with the shaman at once; braves fill the band
    /// up to <c>bandSizeMin</c>. Fits less for every known enemy soldier.
    /// </summary>
    public sealed class RushTactic : ITactic
    {
        /// <summary>Last tick a rush may start (5 minutes).</summary>
        public const int StartsBefore = 14400;

        /// <summary>Warriors it waits for.</summary>
        public const int Warriors = 6;

        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 10;

        private const int EnoughWarriors = 1;

        /// <inheritdoc />
        public TacticId Id => TacticId.Rush;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) =>
            facts.Tick < facts.Clock.Ticks(StartsBefore + TacticsModule.WaveWaitTicks) && facts.Warriors > 0 && facts.Strategy.HasTarget && facts.TargetTowers == 0;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Max(10, 90 - (10 * facts.TargetSoldiers));

        /// <inheritdoc />
        public void Plan(TacticPlan plan) =>
            plan.Add(TacticStepKind.WaitFor, EnoughWarriors, 2880).Add(TacticStepKind.Wave, 0, TacticsModule.WaveWaitTicks);

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => condition != EnoughWarriors || facts.Warriors >= Warriors;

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
            wave.MaxCount = MaxBand;
            wave.FillBraves = true;
            wave.Spells = true;
        }
    }
}
