using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>brave-rush</c> (tier 1): in the first 10 minutes, against a target with no known towers or soldiers, a band of
    /// <see cref="MinBand"/>-<see cref="MaxBand"/> braves (soldiers ready join) with the shaman, at once. Needs that many spare
    /// braves above <c>minBraves</c>.
    /// </summary>
    public sealed class BraveRushTactic : ITactic
    {
        /// <summary>Last tick a brave rush may start (10 minutes).</summary>
        public const int StartsBefore = 28800;

        /// <summary>Fewest people in the band.</summary>
        public const int MinBand = 10;

        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 20;

        /// <inheritdoc />
        public TacticId Id => TacticId.BraveRush;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) =>
            facts.Tick < facts.Clock.Ticks(StartsBefore) && facts.Strategy.HasTarget && facts.TargetTowers == 0 && facts.TargetSoldiers == 0 && facts.SpareBraves >= MinBand;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 60;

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
            wave.MinCount = MinBand;
            wave.MaxCount = MaxBand;
            wave.BraveShare = 100;
            wave.WorkingBraves = true;
            wave.Spells = true;
        }
    }
}
