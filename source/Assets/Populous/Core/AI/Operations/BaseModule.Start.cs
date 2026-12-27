using System;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    // Start centre: with no building yet and no centre fixed by a level or script, candidate centres every StartStep cells
    // within StartCells (StartCellsNoTower without a tower to start out of reach: huts need an own building or the site near)
    // of the natural centre (site, else shaman) on its land mass are scored over several thinks (StartChecks per think):
    // buildable room for huts round it (SpotQuality.BuildableRoom), minus a narrow passage, minus StartCellCost per cell moved,
    // minus StartEnemyCost per cell it comes closer to a known enemy (base or shaman; never within StartEnemyCells). The best
    // becomes the start centre only when it beats the natural one by StartMargin.
    public sealed partial class BaseModule
    {
        private const byte StartIdle = 0;
        private const byte StartSearching = 1;
        private const byte StartDone = 2;

        /// <summary>Cells between start candidates.</summary>
        public const int StartStep = 3;

        /// <summary>Farthest a start centre moves from the natural one, in cells.</summary>
        public const int StartCells = 18;

        /// <summary>Farthest without a tower type (the huts must still reach the site).</summary>
        public const int StartCellsNoTower = 6;

        /// <summary>Candidates scored per think.</summary>
        public const int StartChecks = 48;

        /// <summary>Score a start centre loses per cell from the natural centre (room is about 1000 per free sample).</summary>
        public const int StartCellCost = 100;

        /// <summary>Score lost per cell a start centre comes closer to a known enemy.</summary>
        public const int StartEnemyCost = 500;

        /// <summary>A start centre never lies within this many cells of a known enemy.</summary>
        public const int StartEnemyCells = 24;

        /// <summary>How much a start centre must beat the natural one by (about two free room samples).</summary>
        public const int StartMargin = 2000;

        /// <summary>The start centre holds until the tribe has this many buildings (then their mean, as before).</summary>
        public const int StartHoldBuildings = 6;

        private void SearchStart(in AiContext context, BaseLayout layout)
        {
            MapFacts map = context.Map;
            if (_start == StartIdle)
            {
                ref readonly var own = ref _ai.Knowledge.Own;
                if (own.Buildings > 0 || !TryNatural(context, out _natural))
                {
                    _start = StartDone; // a level that starts with buildings keeps their centre
                    layout.StartPending = false;
                    return;
                }

                layout.StartPending = true;
                if (map.Version == 0)
                {
                    return;
                }

                _start = StartSearching;
                _startCursor = 0;
                _naturalScored = false;
                _bestScore = long.MinValue;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            int reach = HasTowerType(context) ? StartCells : StartCellsNoTower;
            int steps = reach / StartStep;
            int side = (2 * steps) + 1;
            int total = side * side;
            int hutRadius = HutRadius(context);
            int narrow = context.Parameters.Get(_ai.MapParameters.NarrowCells);
            int home = map.LandmassOf(view, _natural);
            CellCoord middle = metrics.CellOf(_natural);
            if (!_naturalScored)
            {
                // long.MinValue = a known enemy within StartEnemyCells of it: any candidate beats it (move away).
                _naturalScore = Score(context, land, middle, 0, hutRadius, narrow);
                _naturalScored = true;
            }

            for (int checks = 0; checks < StartChecks && _startCursor < total; checks++)
            {
                int index = _startCursor++;
                int dx = (index % side) - steps;
                int dz = (index / side) - steps;
                if ((dx == 0 && dz == 0) || (dx * dx) + (dz * dz) > steps * steps)
                {
                    continue;
                }

                CellCoord cell = metrics.WrapCell(middle.X + (dx * StartStep), middle.Z + (dz * StartStep));
                WorldCoord at = metrics.CellCenter(cell);
                if (land == null || !PassageWidth.IsOpen(land, land.Metrics.NodeOf(at)) || map.LandmassOf(view, at) != home)
                {
                    continue;
                }

                long score = Score(context, land, cell, StepLength(dx, dz) * StartStep, hutRadius, narrow);
                if (score > _bestScore)
                {
                    _bestScore = score;
                    _best = cell;
                }
            }

            if (_startCursor < total)
            {
                return;
            }

            _start = StartDone;
            layout.StartPending = false;
            if (_bestScore != long.MinValue && (_naturalScore == long.MinValue || _bestScore >= _naturalScore + StartMargin) && _ai.Knowledge.Own.Buildings == 0)
            {
                layout.HasStartCentre = true;
                layout.StartCentre = metrics.CellCenter(_best);
                _dirty = true;
            }
        }

        // Room for huts round `cell`, minus a narrow passage, the cells moved and the cells gained towards a known enemy;
        // long.MinValue when a known enemy is too near.
        private long Score(in AiContext context, NavGrid land, CellCoord cell, int movedCells, int hutRadius, int narrow)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord at = metrics.CellCenter(cell);
            long score = SpotQuality.BuildableRoom(view, land, cell, BaseLayout.OutpostCells, hutRadius) - ((long)movedCells * StartCellCost);
            int width = PassageWidth.Cells(land, at, narrow);
            if (narrow > 0 && width < narrow)
            {
                score -= SpotQuality.NarrowPenalty + ((narrow - width) * SpotQuality.NarrowPerCell);
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw((byte)raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe)
                    || !TryEnemyAt(context, tribe, out WorldCoord enemy))
                {
                    continue;
                }

                int near = metrics.DistanceUnits(at, enemy) / MapMetrics.UnitsPerCell;
                if (near < StartEnemyCells)
                {
                    return long.MinValue;
                }

                int before = metrics.DistanceUnits(_natural, enemy) / MapMetrics.UnitsPerCell;
                if (near < before)
                {
                    score -= (long)(before - near) * StartEnemyCost;
                }
            }

            return score;
        }

        private bool TryEnemyAt(in AiContext context, TribeId tribe, out WorldCoord at)
        {
            EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, context.View.Map.Metrics);
            if (estimate.HasBase)
            {
                at = estimate.BaseCentre;
                return true;
            }

            at = estimate.ShamanPosition;
            return !estimate.Shaman.IsNone;
        }

        // The natural centre with no building: the reincarnation site, else the shaman.
        private bool TryNatural(in AiContext context, out WorldCoord centre)
        {
            if (context.View.Sites.TryGetCentre(context.Tribe, out centre))
            {
                return true;
            }

            ref readonly var own = ref _ai.Knowledge.Own;
            centre = own.ShamanPosition;
            return !own.Shaman.IsNone;
        }

        private static bool HasTowerType(in AiContext context)
        {
            MatchDefinitions definitions = context.View.Definitions;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                if (definitions.Building(DefinitionIndex.FromInt(b)).Has(BuildingRoles.Garrison) && context.View.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(b)))
                {
                    return true;
                }
            }

            return false;
        }

        private static int HutRadius(in AiContext context)
        {
            MatchDefinitions definitions = context.View.Definitions;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                ref readonly BuildingStats stats = ref definitions.Building(DefinitionIndex.FromInt(b));
                if (stats.Has(BuildingRoles.Housing) && !stats.IsUpgradeStage)
                {
                    return stats.Footprint.RadiusCells(0);
                }
            }

            return 2;
        }

        private static int StepLength(int dx, int dz) => (int)Populous.Core.Mathematics.IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));
    }
}
