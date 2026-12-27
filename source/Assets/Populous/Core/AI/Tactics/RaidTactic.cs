using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>raid</c> (tier 1, Harass): a small band (<see cref="MinBand"/>-<see cref="MaxBand"/>, troops only; braves fill it
    /// while soldiers are few) on the most exposed known building of the target: none within tower reach, fewest known soldiers
    /// near it. One wave a run. From <c>raidStartAfter</c> on, paced by <c>raidCooldown</c>, not by
    /// <c>firstAttackAfter</c>/<c>waveInterval</c> (<see cref="WaveSpec.Small"/>).
    /// </summary>
    public sealed class RaidTactic : ITactic
    {
        /// <summary>Fewest people in the band.</summary>
        public const int MinBand = 4;

        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 8;

        /// <inheritdoc />
        public TacticId Id => TacticId.Raid;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) =>
            facts.Tick >= facts.RaidStartAfter && facts.Strategy.HasTarget && facts.Strategy.Soldiers + facts.SpareBraves >= MinBand;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 70;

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
            wave.MinCount = MinBand;
            wave.MaxCount = MaxBand;
            wave.FillBraves = true;
            wave.Spells = false;
            wave.Target = WaveTarget.Exposed;
            wave.Small = true;
        }
    }
}
