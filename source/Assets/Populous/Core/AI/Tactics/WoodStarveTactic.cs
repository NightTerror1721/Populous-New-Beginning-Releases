using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>wood-starve</c> (tier 3, Harass, Economic): a small band (<see cref="MinBand"/>-<see cref="MaxBand"/>, troops
    /// only; braves fill it while soldiers are few) on the wood cluster nearest the enemy's known base, where its woodcutters
    /// and carriers are. One wave a run.
    /// </summary>
    public sealed class WoodStarveTactic : ITactic
    {
        /// <summary>Fewest people in the band.</summary>
        public const int MinBand = 4;

        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 8;

        /// <inheritdoc />
        public TacticId Id => TacticId.WoodStarve;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Strategy.Soldiers + facts.SpareBraves >= MinBand;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 55;

        /// <inheritdoc />
        public void Plan(TacticPlan plan)
        {
            plan.Add(TacticStepKind.Wave, 0, TacticsModule.WaveWaitTicks);
        }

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
            wave.MinCount = MinBand;
            wave.MaxCount = MaxBand;
            wave.FillBraves = true;
            wave.Spells = false;
            wave.Target = WaveTarget.Woodland;
        }
    }
}
