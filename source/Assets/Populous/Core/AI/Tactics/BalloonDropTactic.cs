using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>balloon-drop</c> (tier 3, Cunning, Transport): a small elite band (at most <see cref="MaxBand"/>, no braves) by
    /// balloon on the target's training buildings (score x8). While it runs the route weights favour balloons (modeBalloon
    /// 100, the other modes 10). Needs soldiers and a balloon it can have; fits best with no foot route.
    /// </summary>
    public sealed class BalloonDropTactic : ITactic
    {
        /// <summary>Most people in the band.</summary>
        public const int MaxBand = 6;

        /// <inheritdoc />
        public TacticId Id => TacticId.BalloonDrop;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Strategy.Soldiers > 0 && facts.CanBalloon;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts)
        {
            if (facts.FootRoute)
            {
                return 40;
            }

            return 75;
        }

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.Wave, 0, 2 * TacticsModule.WaveWaitTicks); // balloons take time

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Set(parameters, "modeBalloon", 100);
            TacticSettings.Set(parameters, "modeFoot", 10);
            TacticSettings.Set(parameters, "modeBoat", 10);
            TacticSettings.Set(parameters, "modeBridge", 10);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
            wave.MaxCount = MaxBand;
            wave.BraveShare = 0;
            wave.Target = WaveTarget.Training;
            wave.Spells = true;
        }
    }
}
