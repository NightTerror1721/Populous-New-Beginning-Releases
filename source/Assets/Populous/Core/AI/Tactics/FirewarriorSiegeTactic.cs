using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>firewarrior-siege</c> (tier 3): firewarriors first (at least <see cref="MinFirewarriors"/>) with warriors as a
    /// screen (at least <see cref="MinWarriors"/>), no braves, troops only, on the target's towers (score x8). Fits best
    /// against towers. The tower on high ground near the target waits for the forward-tower systems.
    /// </summary>
    public sealed class FirewarriorSiegeTactic : ITactic
    {
        /// <summary>Fewest firewarriors.</summary>
        public const int MinFirewarriors = 3;

        /// <summary>Fewest warriors for the screen.</summary>
        public const int MinWarriors = 2;

        /// <inheritdoc />
        public TacticId Id => TacticId.FirewarriorSiege;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Firewarriors >= MinFirewarriors && facts.Warriors >= MinWarriors;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts)
        {
            if (facts.TargetTowers > 0)
            {
                return 80;
            }

            return 55;
        }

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
            wave.PreferRole = (int)Data.Definitions.UnitRole.Firewarrior;
            wave.BraveShare = 0;
            wave.Spells = false;
        }
    }
}
