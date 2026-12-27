using System;
using Populous.AI.Claims;
using Populous.AI.Parameters;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Tribes;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Wood manager (plan F15.5b, design module <c>wood</c>): every 16 turns (forecast every 64) it keeps a stock of wood
    /// at the stock spot inside the band [low, high] = demand × <c>stockLow</c>/<c>stockHigh</c> + the scarcity reserve, with
    /// hysteresis: below low one StockWood batch of gatherers (at most <c>maxGatherers</c> of the braves, <c>batchTrips</c>
    /// trips each) fills it to high, then they go back to idle. Neutral piles outside the base and within <c>woodRadius</c>
    /// are carried to the stock first (CollectPiles). When no brave is free it takes braves above the housing share out of
    /// huts (Unhouse). Trees: the fullest above <c>keepPerTree</c>, nearest the stock spot, outside danger. The tribe's
    /// wood left per tree (<see cref="SetWoodKeepCommand"/>, which its builders obey too) follows <c>keepPerTree</c> (a skill
    /// curve: novices fell whole trees), 0 while no tree in reach has wood above it and plans wait (fell rather than stall).
    /// </summary>
    public sealed class WoodModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new WoodFactory();

        /// <summary>Wood within this many cells of the stock spot counts as stock.</summary>
        public const int StockRadiusCells = 3;

        /// <summary>Cells from the base centre to the stock spot, on the growth side.</summary>
        public const int StockSpotCells = 3;

        private const int ForecastTurns = 64;
        private const int MaxCrew = 32;
        private const int PileTrips = 4;

        private readonly TribeAi _ai;
        private readonly EntityId[] _free = new EntityId[MaxCrew];
        private readonly EntityId[] _housed = new EntityId[MaxCrew];
        private int _freeCount;
        private int _housedCount;
        private int _braves;
        private int _bravesHoused;
        private bool _dirty = true;

        private WoodModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Wood;

        /// <inheritdoc />
        public int PeriodTurns => 16;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            // A plan placed, finished or lost changes the demand: forecast again at the next think.
            SimEventKind kind = simEvent.Kind;
            if (kind == SimEventKinds.BuildingPlaced || kind == SimEventKinds.BuildingCompleted || kind == SimEventKinds.BuildingRemoved
                || kind == SimEventKinds.BuildingDestroyed)
            {
                _dirty = true;
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!layout.HasCentre)
            {
                return;
            }

            WoodBudget budget = _ai.Wood;
            PlaceStockSpot(context, layout, budget);
            if (_dirty || budget.ForecastTurn == long.MinValue || context.Turn - budget.ForecastTurn >= ForecastTurns)
            {
                _dirty = false;
                Forecast(context, layout, budget);
            }

            KeepTrees(context, budget);
            budget.Stock = WoodNear(context.View, budget.StockSpot, StockRadiusCells);
            budget.OnTheWay = TripsOwed(context);
            ScanBraves(context, layout);
            if (!Busy(context, AiTaskKind.CollectPiles))
            {
                CollectPiles(context, layout, budget);
            }

            if (!Busy(context, AiTaskKind.StockWood) && budget.Stock + budget.OnTheWay < budget.Low && budget.Scarcity != WoodScarcity.Depleted)
            {
                StartBatch(context, layout, budget);
            }
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => hasher.Add(_dirty);

        /// <summary>Cells past the build radius the wood reach starts at (the base's own ground and its edge).</summary>
        public const int ReachMarginCells = 2;

        /// <summary>Cells the wood reach widens by while too few trees are in it.</summary>
        public const int ReachStepCells = 8;

        private const int MaxReachSteps = 8;
        private readonly int[] _stepTrees = new int[MaxReachSteps];
        private readonly int[] _stepCapital = new int[MaxReachSteps];

        private static void PlaceStockSpot(in AiContext context, BaseLayout layout, WoodBudget budget)
        {
            int scale = StockSpotCells * MapMetrics.UnitsPerCell / BaseLayout.SideScale;
            WorldOffset side = WorldOffset.FromUnits(layout.SideX * scale, layout.SideZ * scale);
            budget.StockSpot = context.View.Map.Metrics.Wrap(layout.Centre + side);
            budget.HasStockSpot = true;
        }

        // Demand (open plans), trees in reach, scarcity and the band.
        private void Forecast(in AiContext context, BaseLayout layout, WoodBudget budget)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            IWorldView view = context.View;
            int demand = 0;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner == context.Tribe && (building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Construction))
                {
                    demand += Math.Max(0, view.Definitions.Building(building.Definition).WoodCost - building.Wood - building.WoodIncoming);
                }
            }

            // Capital = wood above the tribe's keep (keepPerTree, no Scarce +1: that only steers the stock trips' tree pick),
            // what its gatherers and builders can still take; KeepTrees drops the keep when it is 0.
            int keep = context.Parameters.Get(_ai.OperationsParameters.KeepPerTree);

            // The reach (level 23: a base at the map edge had 2 trees in woodRadius and stayed Depleted): woodRadius or the
            // build radius + ReachMarginCells, widened ReachStepCells at a time up to woodRadiusMax until scarceTrees trees are
            // in it.
            int first = Math.Max(context.Parameters.Get(ids.WoodRadius), layout.BuildRadius + ReachMarginCells);
            int max = Math.Max(first, context.Parameters.Get(ids.WoodRadiusMax));
            int steps = Math.Min(MaxReachSteps, ((max - first + ReachStepCells - 1) / ReachStepCells) + 1);
            Array.Clear(_stepTrees, 0, MaxReachSteps);
            Array.Clear(_stepCapital, 0, MaxReachSteps);
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            MapMetrics metrics = view.Map.Metrics;
            int maxUnits = max * MapMetrics.UnitsPerCell;
            int land = context.Map.LandmassOf(view, budget.StockSpot);
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData item = ref scenery.Read(slot);
                if (item.Wood <= 0 || !IsTree(view, item) || !metrics.IsWithinUnits(layout.Centre, item.Transform.Position, maxUnits)
                    || !SameLand(context, land, item.Transform.Position)) // trees over water stop no widening: nobody fetches them
                {
                    continue;
                }

                int cells = metrics.DistanceUnits(layout.Centre, item.Transform.Position) / MapMetrics.UnitsPerCell;
                int step = 0;
                if (cells > first)
                {
                    step = Math.Min(steps - 1, (cells - first + ReachStepCells - 1) / ReachStepCells);
                }

                _stepTrees[step]++;
                _stepCapital[step] += Math.Max(0, item.Wood - keep);
            }

            int scarce = context.Parameters.Get(ids.ScarceTrees);
            int trees = 0;
            int capital = 0;
            int used = 0;
            for (int step = 0; step < steps; step++)
            {
                trees += _stepTrees[step];
                capital += _stepCapital[step];
                used = step;
                if (trees >= scarce)
                {
                    break;
                }
            }

            budget.Reach = Math.Min(max, first + (used * ReachStepCells));

            WoodScarcity scarcity = WoodScarcity.Normal;
            if (trees == 0)
            {
                scarcity = WoodScarcity.Depleted;
            }
            else if (trees < context.Parameters.Get(ids.ScarceTrees))
            {
                scarcity = WoodScarcity.Scarce;
            }
            else if (trees > context.Parameters.Get(ids.AbundantTrees))
            {
                scarcity = WoodScarcity.Abundant;
            }

            int reserve = Reserve(context, scarcity);
            budget.Demand = demand;
            budget.TreesInReach = trees;
            budget.Capital = capital;
            budget.Scarcity = scarcity;
            budget.Low = (int)Math.Min(int.MaxValue, ((long)demand * context.Parameters.Get(ids.StockLow) / 100) + reserve);
            budget.High = Math.Max(budget.Low, (int)Math.Min(int.MaxValue, ((long)demand * context.Parameters.Get(ids.StockHigh) / 100) + reserve));
            budget.ForecastTurn = context.Turn;
        }

        // Below low: one batch with enough gatherers to reach high (capped), taking braves out of huts if none is free.
        private void StartBatch(in AiContext context, BaseLayout layout, WoodBudget budget)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int trips = Math.Max(1, context.Parameters.Get(ids.BatchTrips));
            int deficit = budget.High - budget.Stock - budget.OnTheWay;
            int wanted = Math.Min((deficit + trips - 1) / trips, Math.Max(1, _braves * context.Parameters.Get(ids.MaxGatherers) / 100));
            if (wanted <= 0)
            {
                return;
            }

            if (_freeCount == 0)
            {
                Unhouse(context, wanted);
                return;
            }

            if (!TryPickTree(context, layout, budget, out EntityId tree)
                || !context.Ai.TryCreateTask(AiTaskKind.StockWood, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            int crew = Math.Min(wanted, _freeCount);
            ref AiTask batch = ref context.Tasks.Get(task);
            batch.TargetEntity = tree;
            batch.TargetPoint = budget.StockSpot;
            batch.TripsOwed = Math.Min(deficit, crew * trips);
            Claim(context, task, _free, _freeCount - crew, crew);
            _freeCount -= crew;
        }

        // Neutral piles outside the base and within woodRadius go to the stock (the nearest one, a couple of gatherers).
        private void CollectPiles(in AiContext context, BaseLayout layout, WoodBudget budget)
        {
            if (_freeCount == 0)
            {
                return;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int radius = Math.Max(budget.Reach, context.Parameters.Get(_ai.OperationsParameters.WoodRadius));
            int land = context.Map.LandmassOf(view, budget.StockSpot);
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            EntityId best = EntityId.None;
            int bestDistance = int.MaxValue;
            int bestWood = 0;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData item = ref scenery.Read(slot);
                WorldCoord at = item.Transform.Position;
                if (item.Wood <= 0 || !IsPile(view, item) || layout.IsWithin(metrics, at, layout.BuildRadius) || !layout.IsWithin(metrics, at, radius)
                    || EconomyModule.DangerPercent(context, at) >= EconomyModule.HutDangerPercent || !SameLand(context, land, at))
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(budget.StockSpot, at);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = scenery.IdAt(slot);
                    bestWood = item.Wood;
                }
            }

            if (best.IsNone || !context.Ai.TryCreateTask(AiTaskKind.CollectPiles, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value,
                    out AiTaskId task))
            {
                return;
            }

            int crew = Math.Min(Math.Min(2, bestWood), _freeCount);
            ref AiTask collect = ref context.Tasks.Get(task);
            collect.TargetEntity = best;
            collect.TargetPoint = budget.StockSpot;
            collect.TripsOwed = Math.Min(bestWood, PileTrips);
            Claim(context, task, _free, _freeCount - crew, crew);
            _freeCount -= crew;
        }

        // The fullest tree above keepPerTree near the stock spot (score = wood × 64 − distance in cells), outside danger.
        private bool TryPickTree(in AiContext context, BaseLayout layout, WoodBudget budget, out EntityId tree)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int radius = Math.Max(budget.Reach, context.Parameters.Get(_ai.OperationsParameters.WoodRadius));
            int keep = KeepPerTree(context, budget.Scarcity);
            bool takeBest = context.Rng.Chance(context.Parameters.Get(_ai.OperationsParameters.WoodPlanning));
            int land = context.Map.LandmassOf(view, budget.StockSpot);
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            tree = EntityId.None;
            long bestScore = long.MinValue;
            int candidates = 0;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData item = ref scenery.Read(slot);
                WorldCoord at = item.Transform.Position;
                if (item.Wood <= keep || !IsTree(view, item) || !layout.IsWithin(metrics, at, radius)
                    || EconomyModule.DangerPercent(context, at) >= EconomyModule.HutDangerPercent || !SameLand(context, land, at))
                {
                    continue;
                }

                long score = ((long)item.Wood * 64) - (metrics.DistanceUnits(budget.StockSpot, at) / MapMetrics.UnitsPerCell);
                candidates++;
                bool take = takeBest ? score > bestScore : context.Rng.NextInt(candidates) == 0;
                if (take)
                {
                    bestScore = score;
                    tree = scenery.IdAt(slot);
                }
            }

            return !tree.IsNone;
        }

        // Braves above the housing share come out of huts; they are free for the next batch.
        private void Unhouse(in AiContext context, int wanted)
        {
            int share = context.Parameters.Get(_ai.OperationsParameters.HousingShare);
            int floor = (int)(((long)share * _braves + 99) / 100);
            int spare = Math.Min(Math.Min(wanted, _housedCount), _bravesHoused - floor);
            if (spare <= 0 || Busy(context, AiTaskKind.Unhouse)
                || !context.Ai.TryCreateTask(AiTaskKind.Unhouse, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            Claim(context, task, _housed, _housedCount - spare, spare);
            _housedCount -= spare;
        }

        // Free braves (idle, outside, unclaimed, within the defence radius) and unclaimed braves sitting in huts.
        private void ScanBraves(in AiContext context, BaseLayout layout)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            OwnUnits own = context.Units;
            _freeCount = _housedCount = 0;
            _braves = own.Braves;
            _bravesHoused = own.BravesResting;
            UnitQuery housed = new UnitQuery { Roles = UnitRoleMask.Brave, Resting = true, Busy = true, WoodCarriers = true };
            UnitQuery free = new UnitQuery { Roles = UnitRoleMask.Brave };
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (unit.Place == OwnUnitPlace.Resting)
                {
                    if (own.Matches(i, in housed, context.Claims))
                    {
                        Add(_housed, ref _housedCount, unit.Id); // the hut's keeper stays
                    }
                }
                else if (own.Matches(i, in free, context.Claims) && layout.IsWithin(metrics, unit.Position, layout.DefenceRadius))
                {
                    Add(_free, ref _freeCount, unit.Id);
                }
            }
        }

        // The tribe's policy for every gatherer and builder: keepPerTree; none when wood is Depleted or nothing in reach is
        // above it while plans need wood. Sent only when it differs from the world's.
        private void KeepTrees(in AiContext context, WoodBudget budget)
        {
            int keep = context.Parameters.Get(_ai.OperationsParameters.KeepPerTree);
            if (budget.Scarcity == WoodScarcity.Depleted || (budget.Capital <= 0 && budget.Demand > 0))
            {
                keep = 0;
            }

            keep = Math.Min(keep, TribeEconomyState.MaxWoodKeep);
            if (context.View.Tribes[context.Tribe].WoodKeep != keep)
            {
                context.Orders.Send(new SetWoodKeepCommand(keep), AiTaskId.None);
            }
        }

        private int KeepPerTree(in AiContext context, WoodScarcity scarcity)
        {
            int keep = context.Parameters.Get(_ai.OperationsParameters.KeepPerTree);
            return scarcity == WoodScarcity.Scarce ? keep + 1 : keep;
        }

        private int Reserve(in AiContext context, WoodScarcity scarcity)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            switch (scarcity)
            {
                case WoodScarcity.Abundant:
                    return context.Parameters.Get(ids.ReserveAbundant);
                case WoodScarcity.Scarce:
                    return context.Parameters.Get(ids.ReserveScarce);
                case WoodScarcity.Depleted:
                    return 0;
                default:
                    return context.Parameters.Get(ids.ReserveNormal);
            }
        }

        private static int WoodNear(IWorldView view, WorldCoord spot, int cells)
        {
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            int wood = 0;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (scenery.IsAliveSlot(slot))
                {
                    ref readonly SceneryData item = ref scenery.Read(slot);
                    if (item.Wood > 0 && IsPile(view, item) && metrics.IsWithinUnits(spot, item.Transform.Position, cells * MapMetrics.UnitsPerCell))
                    {
                        wood += item.Wood;
                    }
                }
            }

            return wood;
        }

        // Trips not yet sent + gatherers out (each brings about one unit: a load is one unit).
        private static int TripsOwed(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            int owed = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && (tasks.At(slot).Kind == AiTaskKind.StockWood || tasks.At(slot).Kind == AiTaskKind.CollectPiles))
                {
                    owed += tasks.At(slot).TripsOwed + context.Claims.CountOf(ClaimOwner.ForTask(tasks.At(slot).Id));
                }
            }

            return owed;
        }

        private static bool Busy(in AiContext context, AiTaskKind kind)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == kind)
                {
                    return true;
                }
            }

            return false;
        }

        // On the stock spot's land mass (walkable without a boat); anything goes before the map is analysed.
        private static bool SameLand(in AiContext context, int land, WorldCoord at) => land < 0 || context.Map.LandmassOf(context.View, at) == land;

        private static bool IsTree(IWorldView view, in SceneryData item) => (view.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Tree) != 0;

        private static bool IsPile(IWorldView view, in SceneryData item) => (view.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Pile) != 0;

        private static void Claim(in AiContext context, AiTaskId task, EntityId[] units, int from, int count)
        {
            ClaimOwner owner = ClaimOwner.ForTask(task);
            for (int i = from; i < from + count; i++)
            {
                context.Claims.TryClaim(units[i], owner);
            }
        }

        private static void Add(EntityId[] list, ref int count, EntityId id)
        {
            if (count < list.Length)
            {
                list[count++] = id;
            }
        }

        private sealed class WoodFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new WoodModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_free);
            writer.AddArray(_housed);
            writer.Add(_freeCount);
            writer.Add(_housedCount);
            writer.Add(_braves);
            writer.Add(_bravesHoused);
            writer.Add(_dirty);
            writer.AddArray(_stepTrees);
            writer.AddArray(_stepCapital);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_free.AsSpan());
            reader.ReadArray(_housed.AsSpan());
            _freeCount = reader.ReadInt();
            _housedCount = reader.ReadInt();
            _braves = reader.ReadInt();
            _bravesHoused = reader.ReadInt();
            _dirty = reader.ReadBool();
            reader.ReadArray(_stepTrees.AsSpan());
            reader.ReadArray(_stepCapital.AsSpan());
        }
    }
}
