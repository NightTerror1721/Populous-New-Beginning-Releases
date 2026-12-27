using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>preacher-infiltration</c> (tier 3, Faith): preachers first (at least <see cref="MinPreachers"/> idle) with a warrior
    /// escort, no firewarriors (preachable) and no braves, troops only. Fits best against an army of soldiers.
    /// </summary>
    public sealed class PreacherInfiltrationTactic : ITactic
    {
        /// <summary>Fewest idle preachers.</summary>
        public const int MinPreachers = 2;

        /// <summary>Fewest warriors for the escort.</summary>
        public const int MinWarriors = 2;

        /// <inheritdoc />
        public TacticId Id => TacticId.PreacherInfiltration;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Preachers >= MinPreachers && facts.Warriors >= MinWarriors;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => System.Math.Min(85, 45 + (4 * facts.TargetSoldiers));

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
            wave.PreferRole = (int)Data.Definitions.UnitRole.Preacher;
            wave.SkipRole = (int)Data.Definitions.UnitRole.Firewarrior;
            wave.BraveShare = 0;
            wave.Spells = false;
        }
    }
}
