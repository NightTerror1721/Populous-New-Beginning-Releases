using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// <c>spy-sabotage</c> (tier 3, Cunning): one mission: up to <see cref="SpiesPerRun"/> free spies disguise and sabotage
    /// the target's known building with the most value for the walk (value x 1024 / (cells + 16), reachable on foot; what is known, not the live world), through Military's Sabotage mission. It succeeds with
    /// the mission (the building gone or the spies done). Waiting for the enemy army to be away is left for later.
    /// </summary>
    public sealed class SpySabotageTactic : ITactic, ITacticMission
    {
        /// <summary>Most spies sent.</summary>
        public const int SpiesPerRun = 3;

        /// <inheritdoc />
        public TacticId Id => TacticId.SpySabotage;

        /// <inheritdoc />
        public bool IsPossible(in TacticFacts facts) => facts.Strategy.HasTarget && facts.Spies > 0;

        /// <inheritdoc />
        public int Suitability(in TacticFacts facts) => 60;

        /// <inheritdoc />
        public void Plan(TacticPlan plan) => plan.Add(TacticStepKind.Mission, 0, TacticsModule.WaveWaitTicks);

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
        }

        /// <inheritdoc />
        public bool StartMission(int mission, in AiContext context, in TacticFacts facts, in TacticRun run, out AiTaskId task)
        {
            task = AiTaskId.None;
            TribeAi ai = context.Ai;
            if (!(ai.Ports.Military is IMissionRunner military))
            {
                return false;
            }

            IWorldView view = context.View;
            if (run.Enemy.IsNeutral || !ai.Base.HasCentre)
            {
                return false;
            }

            MapMetrics metrics = view.Map.Metrics;
            WorldCoord home = ai.Base.Centre;
            EntityId best = EntityId.None;
            long bestScore = -1;
            var known = new KnownEnemyCursor(ai.Knowledge, view, run.Enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                long cells = metrics.DistanceUnits(home, known.Current.Position) / MapMetrics.UnitsPerCell;
                long score = (long)ai.Valuation.BuildingValue(known.Current.Definition) * 1024 / (cells + 16);
                if (score > bestScore && context.Map.Reachable(view, home, known.Current.Position, MoveDomain.Foot))
                {
                    bestScore = score;
                    best = known.Current.Id;
                }
            }

            if (best.IsNone || !military.Sabotage(context, best, SpiesPerRun))
            {
                return false;
            }

            task = military.LastMission;
            return true;
        }
    }
}
