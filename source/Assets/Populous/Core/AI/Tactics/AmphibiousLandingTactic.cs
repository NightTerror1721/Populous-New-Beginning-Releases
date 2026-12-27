using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>amphibious-landing</c> (tier 2, Transport): an assault by boat. While it runs the route weights favour boats
    /// (modeBoat 100, modeFoot and modeBridge 10), so the RoutePlanner lands the wave on the target's coast. Needs soldiers,
    /// a target and a vehicle it can make; fits best when the target cannot be reached on foot (suit 90, else 10). The weights also steer other route plans while it runs.
    /// </summary>
    public sealed class AmphibiousLandingTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.AmphibiousLanding;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.Soldiers > 0 && facts.Strategy.HasTarget && facts.CanTransport;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts)
        {
            if (facts.FootRoute)
            {
                return 10; // a boat trip where feet would do: rarely
            }

            return 90;
        }

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.Wave, 0, 2 * TacticsModule.WaveWaitTicks); // boats take time

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Set(parameters, "modeBoat", 100);
            TacticSettings.Set(parameters, "modeFoot", 10);
            TacticSettings.Set(parameters, "modeBridge", 10);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave) => wave.Spells = true;
    }
}
