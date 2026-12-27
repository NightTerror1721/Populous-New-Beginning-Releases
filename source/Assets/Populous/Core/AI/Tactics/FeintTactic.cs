using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>feint</c> (tier 3, Cunning): a decoy (at most <see cref="DecoyBand"/>, braves fill it, troops only)
    /// leaves first (Send: not waited for), then after <see cref="DelayTicks"/> the main wave leaves at once on
    /// the most valuable target while the defenders deal with the decoy. Two attacks at once: maxAttacks +1 while it runs.
    /// Needs <see cref="MinSoldiers"/> soldiers.
    /// </summary>
    public sealed class FeintTactic : ITactic
    {
        /// <summary>Shape of the decoy wave.</summary>
        public const int DecoyShape = 0;

        /// <summary>Shape of the main wave.</summary>
        public const int MainShape = 1;

        /// <summary>Most people in the decoy.</summary>
        public const int DecoyBand = 4;

        /// <summary>Ticks between the decoy leaving and the main wave (30 s).</summary>
        public const int DelayTicks = 48 * 30;

        /// <summary>Fewest soldiers.</summary>
        public const int MinSoldiers = 8;

        /// <inheritdoc />
        public TacticId Id => TacticId.Feint;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Strategy.Soldiers >= MinSoldiers;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 60;

        /// <inheritdoc />
        public void Plan(TacticPlan plan)
        {
            plan.Add(TacticStepKind.Send, DecoyShape, TacticsModule.WaveWaitTicks);
            plan.Add(TacticStepKind.WaitTicks, DelayTicks);
            plan.Add(TacticStepKind.Wave, MainShape, TacticsModule.WaveWaitTicks);
        }

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Add(parameters, "maxAttacks", 1);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
            wave.Now = true;
            if (shape == DecoyShape)
            {
                wave.MaxCount = DecoyBand;
                wave.FillBraves = true;
                wave.Spells = false;
                return;
            }

            wave.Spells = true;
        }
    }
}
