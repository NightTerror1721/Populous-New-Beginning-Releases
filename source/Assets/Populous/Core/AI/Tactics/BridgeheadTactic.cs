using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>bridgehead</c> (tier 3, Terrain): an assault over a land bridge where the target cannot be reached on foot. While
    /// it runs the route weights favour bridges (modeBridge 100, the other modes 10), so the RoutePlanner asks the Terrain
    /// manager for the bridge and the wave crosses once it stands. Picked only while the target's base is not reachable on foot.
    /// </summary>
    public sealed class BridgeheadTactic : ITactic
    {
        /// <inheritdoc />
        public TacticId Id => TacticId.Bridgehead;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Strategy.Soldiers > 0 && facts.CanBridge;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts)
        {
            if (facts.FootRoute)
            {
                return 0; // feet will do (also once its bridge stands: the run goes on, no new one starts)
            }

            return 80;
        }

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.Wave, 0, 3 * TacticsModule.WaveWaitTicks); // the bridge is cast first

        /// <inheritdoc />
        public bool Test(int condition, in TacticFacts facts, in TacticRun run) => true;

        /// <inheritdoc />
        public bool Fails(in TacticFacts facts, in TacticRun run) => false;

        /// <inheritdoc />
        public void Apply(AiParameters parameters)
        {
            TacticSettings.Set(parameters, "modeBridge", 100);
            TacticSettings.Set(parameters, "modeFoot", 10);
            TacticSettings.Set(parameters, "modeBoat", 10);
            TacticSettings.Set(parameters, "modeBalloon", 10);
        }

        /// <inheritdoc />
        public void Shape(int shape, ref WaveSpec wave)
        {
            wave.Spells = true;
        }
    }
}
