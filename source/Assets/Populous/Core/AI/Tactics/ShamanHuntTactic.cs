using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>shaman-hunt</c> (tier 4, Cunning, Magic): a small band (at most <see cref="MaxBand"/>, no braves, with spells)
    /// on the enemy's known shaman while no known tower covers her (within ExposedCells); covered = no wave until the step
    /// times out. Needs <see cref="MinSoldiers"/> soldiers.
    /// </summary>
    public sealed class ShamanHuntTactic : ITactic
    {
        /// <summary>Fewest soldiers.</summary>
        public const int MinSoldiers = 4;

        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 6;

        /// <inheritdoc />
        public TacticId Id => TacticId.ShamanHunt;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.TargetShamanKnown && facts.Strategy.Soldiers >= MinSoldiers;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts)
        {
            if (facts.AttackCharge)
            {
                return 75; // lightning from the shaman
            }

            return 55;
        }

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
            wave.MaxCount = MaxBand;
            wave.BraveShare = 0;
            wave.Spells = true;
            wave.Target = WaveTarget.Shaman;
        }
    }
}
