using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>hypno-strike</c> (tier 3, Magic): an assault with the shaman holding a hypnotism charge (any spell that takes
    /// enemy people over) against a target with at least <see cref="MinTargetSoldiers"/> known soldiers; the shaman's own
    /// casting in the fight (SpellsModule) turns their core. Needs <see cref="MinSoldiers"/> soldiers.
    /// </summary>
    public sealed class HypnoStrikeTactic : ITactic
    {
        /// <summary>Fewest own soldiers.</summary>
        public const int MinSoldiers = 4;

        /// <summary>Fewest known enemy soldiers (a group worth turning).</summary>
        public const int MinTargetSoldiers = 4;

        /// <inheritdoc />
        public TacticId Id => TacticId.HypnoStrike;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.HypnoCharge && facts.Strategy.Soldiers >= MinSoldiers && facts.TargetSoldiers >= MinTargetSoldiers;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(90, 50 + (5 * facts.TargetSoldiers));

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
            wave.Spells = true;
        }
    }
}
