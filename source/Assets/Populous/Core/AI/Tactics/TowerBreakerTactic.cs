using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>tower-breaker</c> (tier 3, Magic): an assault on the target's towers. Needs <see cref="MinSoldiers"/> soldiers, a
    /// known enemy tower and the shaman with an attack charge; the wave goes for towers (score x8), warriors first, with its
    /// spell plan (plague, lightning: SpellsModule picks what pays).
    /// </summary>
    public sealed class TowerBreakerTactic : ITactic
    {
        /// <summary>Fewest soldiers.</summary>
        public const int MinSoldiers = 4;

        /// <inheritdoc />
        public TacticId Id => TacticId.TowerBreaker;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.TargetTowers > 0 && facts.Strategy.Soldiers >= MinSoldiers && facts.AttackCharge;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(95, 60 + 10 * facts.TargetTowers);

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
            wave.Target = WaveTarget.Towers;
            wave.PreferRole = (int)Data.Definitions.UnitRole.Warrior;
            wave.Spells = true;
        }
    }
}
