using System;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Strategy;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    // F15.12l adaptive expansion: how many huts the tribe aims for now.
    public sealed partial class ConstructionModule
    {
        /// <summary>Hut target share in an Attack posture, in percent.</summary>
        public const int AttackPercent = 75;

        /// <summary>Hut target share in a Defend posture, in percent.</summary>
        public const int DefendPercent = 50;

        /// <summary>Hut target share in a Turtle posture, in percent.</summary>
        public const int TurtlePercent = 40;

        /// <summary>Hut target bonus with an Expand economic goal, in percent.</summary>
        public const int ExpandBonus = 25;

        /// <summary>Hut target bonus with a Grow economic goal, in percent.</summary>
        public const int GrowBonus = 10;

        /// <summary>Hut target share when wood is scarce, in percent.</summary>
        public const int ScarcePercent = 85;

        /// <summary>Hut target share when wood is depleted, in percent.</summary>
        public const int DepletedPercent = 60;

        private int _landVersion = -1;
        private int _landHome = -1;
        private int _landCells;

        /// <summary>The huts wished now for expansion (≤ <see cref="HutCapNow"/>): the cap scaled by the circumstances.</summary>
        public int HutTarget { get; private set; }

        /// <summary>The hard hut cap now: maxHuts, the share of the home land and the population cap.</summary>
        public int HutCapNow { get; private set; }

        /// <summary>The cap for huts wished because housing runs short: maxHuts and the population cap (no land share).</summary>
        public int HousingCap { get; private set; }

        // Once a think: the cap and the target for the first hut type the tribe may build (none: 0).
        private void UpdateHutTarget(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            int hut = -1;
            for (int b = 0; b < view.Definitions.BuildingCount && hut < 0; b++)
            {
                BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(b));
                if (!stats.IsUpgradeStage && !stats.Has(BuildingRoles.LevelOnly) && stats.Has(BuildingRoles.Housing)
                    && view.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(b)))
                {
                    hut = b;
                }
            }

            HutCapNow = 0;
            HousingCap = 0;
            if (hut >= 0)
            {
                HutCap(context, layout, hut, view.Tribes[context.Tribe].MaxPopulation);
            }

            HutTarget = ExpansionTarget(context, HutCapNow);
        }

        /// <summary>
        /// The maxHuts ceiling, never below trainingAfterHuts: a low skill scales a small character cap (raider 8 → 1 at skill 0)
        /// under the huts the first training building waits for, which would leave the tribe with braves only.
        /// </summary>
        public static int HutCeiling(AiParameters parameters, AiOperationsParameters ids) =>
            Math.Max(parameters.Get(ids.MaxHuts), parameters.Get(ids.TrainingAfterHuts));

        // Hard limits: the character's maxHuts ceiling (HutCeiling), the home land mass shared with every other tribe known to have its
        // base there, plus the other land it has settled (hutLandCells a hut) and the level's population cap (huts past it house nobody). Housing need
        // wishes huts up to HousingCap (no land share: a small island still houses its people).
        private void HutCap(in AiContext context, BaseLayout layout, int hut, int maxPopulation)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int cap = HutCeiling(context.Parameters, ids);
            int housing = context.View.Definitions.Building(DefinitionIndex.FromInt(hut)).Definition.Housing;
            if (maxPopulation > 0 && housing > 0)
            {
                cap = Math.Min(cap, (maxPopulation + housing - 1) / housing);
            }

            HousingCap = Math.Max(0, cap);
            int home = HomeLand.Mass(context, layout);
            if (home >= 0)
            {
                int tribes = 1;
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    TribeId tribe = TribeId.FromRaw(raw);
                    if (tribe == context.Tribe)
                    {
                        continue;
                    }

                    EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, context.View.Map.Metrics);
                    if (estimate.HasBase && context.Map.LandmassOf(context.View, estimate.BaseCentre) == home)
                    {
                        tribes++;
                    }
                }

                cap = Math.Min(cap, ((LandCells(context.Map, home) / tribes) + SettledCells(context, layout, home)) / Math.Max(1, context.Parameters.Get(ids.HutLandCells)));
            }

            HutCapNow = Math.Max(0, cap);
        }

        // The cap scaled by the circumstances: posture (Attack, Defend, Turtle; GiveUp stops), an Expand or Grow goal, a
        // threat (none at expansionThreat, shrinking in proportion below it) and wood scarcity. Never under the first
        // trainingAfterHuts huts unless it is 0 (GiveUp, a threat at expansionThreat).
        private int ExpansionTarget(in AiContext context, int cap)
        {
            int percent = 100;
            StrategyState strategy = _ai.StrategyState;
            if (strategy.Active)
            {
                switch (strategy.Posture)
                {
                    case Posture.Attack:
                        percent = AttackPercent;
                        break;
                    case Posture.Defend:
                        percent = DefendPercent;
                        break;
                    case Posture.Turtle:
                        percent = TurtlePercent;
                        break;
                    case Posture.GiveUp:
                        percent = 0;
                        break;
                }

                if (strategy.HasEconomicGoal && strategy.EconomicGoal == Data.AI.AiGoal.Expand)
                {
                    percent += ExpandBonus;
                }
                else if (strategy.HasEconomicGoal && strategy.EconomicGoal == Data.AI.AiGoal.Grow)
                {
                    percent += GrowBonus;
                }
            }

            int stop = Math.Max(1, context.Parameters.Get(_ai.OperationsParameters.ExpansionThreat));
            int threat = Math.Min(stop, _ai.Threats.WorstSeverity);
            percent -= percent * threat / stop;
            if (context.Wood.Scarcity == WoodScarcity.Depleted)
            {
                percent = percent * DepletedPercent / 100;
            }
            else if (context.Wood.Scarcity == WoodScarcity.Scarce)
            {
                percent = percent * ScarcePercent / 100;
            }

            int floor = 0;
            if (percent > 0)
            {
                floor = Math.Min(cap, context.Parameters.Get(_ai.OperationsParameters.TrainingAfterHuts));
            }

            return Math.Min(cap, Math.Max(floor, cap * percent / 100));
        }

        // Land cells of a land mass (coarse cells × 16), kept until the analysis changes.
        private int LandCells(MapFacts map, int home)
        {
            if (map.Version != _landVersion || home != _landHome)
            {
                int coarse = 0;
                int[] cells = map.LandmassOfCell;
                for (int i = 0; i < cells.Length; i++)
                {
                    if (cells[i] == home)
                    {
                        coarse++;
                    }
                }

                _landCells = coarse << (2 * MapFacts.CoarseShift);
                _landVersion = map.Version;
                _landHome = home;
            }

            return _landCells;
        }

        private void AppendTargetTo(ref StateHasher hasher)
        {
            hasher.Add(HutTarget);
            hasher.Add(HutCapNow);
            hasher.Add(HousingCap);
        }
    }
}
