using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Construction manager (plan F15.6a, design module <c>construction</c>): every 8 turns it repairs every damaged
    /// building (always), adopts own plans nobody works on, then, while fewer than <c>maxSitesAtOnce</c> plans are open, places
    /// the first wish: training buildings once <c>trainingAfterHuts</c> huts exist, a hut when free housing falls under
    /// <c>hutMargin</c> (up to <c>maxHuts</c>), the main tower (<c>mainTower</c>). A plan goes on the best legal
    /// <see cref="BuildSpot"/> inside the build radius, facing the base centre, with <c>buildersPerSite</c> free braves.
    /// Refused and stuck spots are avoided for <c>badSpotTicks</c>.
    /// </summary>
    public sealed partial class ConstructionModule : IAiModule, Ports.IBuildRequests
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new ConstructionFactory();

        /// <summary>Spots remembered as bad at once.</summary>
        public const int BadSpots = 16;

        private const int PlaceMatchCells = 3;
        private const int FallbackStep = 3;
        private const int FallbackChecks = 240;

        // Legal spots a ring search scores (SpotQuality) before it takes the best of them (bounds a search on poor ground).
        private const int MaxScored = 48;

        // Score a ring search loses per cell from its middle (as the build spot scan: 16 per cell).
        private const int RingCellCost = 16;
        private const int SiteSearchCells = 6;
        private const int SiteTakenCells = 4;

        private readonly TribeAi _ai;
        private readonly CellCoord[] _badCells = new CellCoord[BadSpots];
        private readonly long[] _badUntil = new long[BadSpots];
        private readonly EntityId[] _builders = new EntityId[16];
        private int _badNext;
        private bool _hasSite;
        private bool _alarmed; // AI cycle 3: an enemy has come at the tribe (base attack, raid, siege or preachers) since the start
        private bool _hutsOnly; // TryWish looks at housing only (the other buildings are at the site limit)
        private bool _extraHut; // the hut being placed comes past the first BaseSites sites: good ground only

        /// <summary>The building type it last found no spot for (−1: none yet); the Terrain manager may flatten one (F15.9b).</summary>
        public int NoSpotBuilding { get; private set; } = -1;

        /// <summary>Sites a small tribe keeps open at once.</summary>
        public const int BaseSites = 3;

        /// <summary>One open site per this many braves past <see cref="BaseSites"/> (up to <c>maxSitesAtOnce</c>).</summary>
        public const int BravesPerExtraSite = 4;

        /// <summary>Requests kept at once (<see cref="Request"/>).</summary>
        public const int MaxRequests = 4;

        /// <summary>Cells the base grows by when no spot is found for a wished building.</summary>
        public const int ExpandCells = 2;

        /// <summary>The base grows at most once in this many ticks (10 s).</summary>
        public const int ExpandEveryTicks = 480;

        /// <summary>Most cells the base grows by for want of spots.</summary>
        public const int MaxExpansion = 8;

        private readonly int[] _requested = { -1, -1, -1, -1 };
        private long _lastExpandTick; // -ExpandEveryTicks at the match rate (constructor)
        private readonly long[] _requestUntil = new long[MaxRequests];

        /// <summary>When <see cref="NoSpotBuilding"/> was set.</summary>
        public long NoSpotTick { get; private set; }
        private CellCoord _site;

        private ConstructionModule(TribeAi ai)
        {
            _ai = ai;
            _outpostFailedTick = -ai.Shared.Clock.Ticks(OutpostRetryTicks);
            _lastExpandTick = -ai.Shared.Clock.Ticks(ExpandEveryTicks);
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Construction;

        /// <inheritdoc />
        public int PeriodTurns => 8;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            SimEventKind kind = simEvent.Kind;
            if (kind == SimEventKinds.BuildingPlaced && simEvent.C == context.Tribe.Raw)
            {
                Placed(context, BuildingEvents.ReadBuilding(simEvent), (int)simEvent.B);
            }
            else if (kind == SimEventKinds.BuildingRefused && simEvent.A == context.Tribe.Raw)
            {
                var anchor = new CellCoord((int)(simEvent.C & 0xFFFF), (int)((simEvent.C >> 16) & 0xFFFF));
                Refused(context, (int)simEvent.B, anchor);
            }
        }

        /// <summary>
        /// Why the last think placed no new site (<see cref="AiWait.None"/> = it placed one; Satisfied = nothing wished,
        /// FewUnits = no builder, NoTarget = no spot, AtLimit = maxSitesAtOnce open). Diagnostics only.
        /// </summary>
        public AiWait Wait { get; private set; }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            Wait = AiWait.NoBase;
            if (!layout.HasCentre || layout.StartPending)
            {
                return;
            }

            Repair(context, layout);
            Adopt(context, layout);
            MarkLanes(context);
            AiOperationsParameters ids = _ai.OperationsParameters;
            // BaseSites open at once plus one per BravesPerExtraSite braves (strategy bible R3: about 3 + braves / 4), capped by
            // maxSitesAtOnce.
            int maxSites = BaseSites;
            if (context.Ai.Ports.Economy is IEconomyFacts economy)
            {
                maxSites += economy.BravesTotal / BravesPerExtraSite;
            }

            maxSites = Math.Min(maxSites, context.Parameters.Get(ids.MaxSitesAtOnce));

            int sites = OpenSites(context, out int hutSites);
            Wait = AiWait.AtLimit;
            PruneOutposts(context, layout);
            UpdateHutTarget(context, layout);
            _towerType = CheapestTower(context);
            BridgeheadPending = NeedsBridgehead(context, layout);
            _strictGround = BridgeheadPending;
            if (BridgeheadPending && sites < maxSites && TryBridgehead(context, layout))
            {
                sites++;
            }

            // Huts count against the limit on their own (strategy bible R3): slow training buildings and towers never hold
            // the housing back; any other building needs room under the limit with every site counted.
            for (int guard = 0; guard < 4 && hutSites < maxSites; guard++)
            {
                _expanding = false;
                if (!TryWish(context, layout, out int building, out bool atMainTower))
                {
                    if (guard == 0)
                    {
                        Wait = AiWait.Satisfied;
                    }

                    return;
                }

                bool isHut = context.View.Definitions.Building(DefinitionIndex.FromInt(building)).Has(BuildingRoles.Housing);
                if (!isHut && sites >= maxSites)
                {
                    // The other buildings are at the limit: the housing wish alone (they never hold the huts back).
                    _hutsOnly = true;
                    bool hutWish = TryWish(context, layout, out building, out atMainTower);
                    _hutsOnly = false;
                    if (!hutWish)
                    {
                        return;
                    }

                    isHut = true;
                }

                if (isHut && _expanding && sites >= maxSites)
                {
                    return; // huts past the housing need (expansion) wait for room under the shared limit: braves train too
                }

                _extraHut = isHut && sites >= BaseSites;

                bool placed = TryPlace(context, layout, building, atMainTower);
                _extraHut = false;
                if (!placed)
                {
                    if (_strictGround)
                    {
                        Wait = AiWait.NoTarget; // only good ground until the bridgehead stands: no outposts, no expansion
                        return;
                    }

                    if (guard == 0)
                    {
                        Wait = AiWait.FewUnits; // no builder free
                        if (NoSpotTick == context.Tick && NoSpotBuilding == building && TryOutpost(context, layout, building))
                        {
                            Wait = AiWait.None; // no room for a hut: an outpost tower goes out to the frontier
                            return;
                        }

                        if (NoSpotTick == context.Tick && NoSpotBuilding == building && TrySettleAbroad(context, layout, building))
                        {
                            Wait = AiWait.None; // nor on the frontier: braves go to other land
                            return;
                        }

                        if (NoSpotTick == context.Tick)
                        {
                            Wait = AiWait.NoTarget; // no spot: the base expands for the next try (throttled, capped)
                            if (layout.Expansion < MaxExpansion && context.Tick - _lastExpandTick >= context.Clock.Ticks(ExpandEveryTicks))
                            {
                                int max = System.Math.Min(context.Parameters.Get(ids.MaxRadius), layout.BuildRadius + MaxExpansion - layout.Expansion);
                                layout.Expand(ExpandCells, max, context.Parameters.Get(ids.DefenceMargin));
                                _lastExpandTick = context.Tick;
                            }
                        }
                    }

                    return;
                }

                Wait = AiWait.None;
                sites++;
                if (isHut)
                {
                    hutSites++;
                }
                if (_expanding && guard == 0)
                {
                    TryFrontierOutpost(context, layout, building);
                }
            }
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Kind != AiTaskKind.Build || task.Status != AiTaskStatus.Failed)
            {
                return;
            }

            if (task.FailReason == AiFailReason.Timeout && !task.TargetEntity.IsNone
                && context.View.Entities.Buildings.TryRead(task.TargetEntity, out int slot)
                && context.View.Entities.Buildings.Read(slot).Phase == BuildingPhase.Plan)
            {
                context.Orders.Send(new Simulation.Commands.Orders.CancelPlanCommand(task.TargetEntity), AiTaskId.None);
            }

            if (task.FailReason == AiFailReason.Timeout || task.FailReason == AiFailReason.Refused)
            {
                MarkBad(task.TargetCell, context.Tick + context.Parameters.Get(_ai.OperationsParameters.BadSpotTicks));
            }
        }

        // Huts before the first training building: trainingAfterHuts, or calmTrainingHuts while no enemy has come at the tribe
        // yet (AI cycle 3: early soldiers and training sites took the braves that breed in huts).
        private int TrainingHuts(in AiContext context)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int huts = context.Parameters.Get(ids.TrainingAfterHuts);
            int calm = context.Parameters.Get(ids.CalmTrainingHuts);
            if (calm <= huts)
            {
                return huts;
            }

            ThreatList threats = context.Threats;
            for (int i = 0; i < threats.Count && !_alarmed; i++)
            {
                ThreatKind kind = threats.At(i).Kind;
                _alarmed = kind == ThreatKind.BaseAttack || kind == ThreatKind.Raid || kind == ThreatKind.Siege || kind == ThreatKind.PreacherConverting;
            }

            return _alarmed ? huts : calm;
        }

        /// <inheritdoc />
        public bool GrowingFirst { get; private set; }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(NoSpotBuilding);
            hasher.Add(_alarmed);
            hasher.Add(GrowingFirst);
            for (int i = 0; i < MaxRequests; i++)
            {
                hasher.Add(_requested[i]);
                hasher.Add(_requestUntil[i]);
            }

            hasher.Add(NoSpotTick);
            hasher.Add(_lastExpandTick);
            AppendExpansionTo(ref hasher);
            AppendTargetTo(ref hasher);
            hasher.Add(_badNext);
            for (int i = 0; i < BadSpots; i++)
            {
                hasher.Add(_badCells[i].X);
                hasher.Add(_badCells[i].Z);
                hasher.Add(_badUntil[i]);
            }
        }

        // ── Events ───────────────────────────────────────────────────────────────────────────────────────────────────

        // The plan a Build task asked for appeared: the nearest waiting task of that building takes it.
        private void Placed(in AiContext context, EntityId plan, int building)
        {
            if (!TaskUnits.TryPosition(context.View, plan, out WorldCoord at))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            AiTaskStore tasks = context.Tasks;
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!Mine(tasks, slot, AiTaskKind.Build))
                {
                    continue;
                }

                ref readonly AiTask task = ref tasks.At(slot);
                if (task.Phase != BuildTaskHandler.Placing || task.DefinitionId != building)
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(metrics.CellCenter(task.TargetCell), at);
                if (distance < bestDistance && distance <= PlaceMatchCells * 2 * MapMetrics.UnitsPerCell)
                {
                    bestDistance = distance;
                    best = slot;
                }
            }

            if (best >= 0)
            {
                ref AiTask found = ref tasks.At(best);
                found.TargetEntity = plan;
                found.Phase = BuildTaskHandler.Building;
            }
        }

        private void Refused(in AiContext context, int building, CellCoord anchor)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, AiTaskKind.Build) && tasks.At(slot).Phase == BuildTaskHandler.Placing
                    && tasks.At(slot).DefinitionId == building && tasks.At(slot).TargetCell == anchor)
                {
                    tasks.At(slot).Phase = BuildTaskHandler.RefusedPhase;
                    return;
                }
            }
        }

        // ── Repairs and orphan plans ─────────────────────────────────────────────────────────────────────────────────

        // Every own finished building missing wood (active, or stopped by damage: Repairing) gets a Repair task once its repair
        // delay is over (it stays at 1) and while danger is low.
        private void Repair(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            int crew = context.Parameters.Get(_ai.OperationsParameters.RepairBuilders);
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                EntityId id = buildings.IdAt(slot);
                if (building.Owner != context.Tribe || (building.Phase != BuildingPhase.Active && !building.Repairing) || building.RepairDelay > 1
                    || building.OnFire
                    || !BuildingRepair.IsSite(view.Definitions, in building) || HasTaskOn(context, id)
                    || EconomyModule.DangerPercent(context, building.Transform.Position) >= EconomyModule.HutDangerPercent)
                {
                    continue;
                }

                int count = PickBuilders(context, layout, building.Transform.Position, crew);
                if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Repair, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    return;
                }

                context.Tasks.Get(task).TargetEntity = id;
                Claim(context, task, count);
            }
        }

        // Own plans or sites without a task (its builders died, placed by a script or the level) get one.
        private void Adopt(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                EntityId id = buildings.IdAt(slot);
                if (building.Owner != context.Tribe || (building.Phase != BuildingPhase.Plan && building.Phase != BuildingPhase.Construction)
                    || building.DismantleMode || building.Repairing || HasTaskOn(context, id))
                {
                    continue; // a damaged building under repair is Repair's
                }

                int count = PickBuilders(context, layout, building.Transform.Position, BuildersFor(context, building.Definition.Value));
                if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Build, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    return;
                }

                ref AiTask created = ref context.Tasks.Get(task);
                created.TargetEntity = id;
                created.DefinitionId = building.Definition.Value;
                created.TargetCell = view.Map.Metrics.CellOf(building.Transform.Position);
                created.Phase = BuildTaskHandler.Building;
                Claim(context, task, count);
            }
        }

        // ── Wish list ────────────────────────────────────────────────────────────────────────────────────────────────

        // The first wish: training buildings (after trainingAfterHuts huts; firewarriors first, ArmyMix.BuildRank) > a hut when housing runs short > the main tower.
        private bool TryWish(in AiContext context, BaseLayout layout, out int wish, out bool atMainTower)
        {
            IWorldView view = context.View;
            AiOperationsParameters ids = _ai.OperationsParameters;
            AiContentIndex content = _ai.Shared.Content;
            MatchDefinitions definitions = view.Definitions;
            int huts = 0;
            int plannedHousing = 0;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase != BuildingPhase.Collapsing
                    && definitions.Building(buildings.Read(slot).Definition).Has(BuildingRoles.Housing))
                {
                    huts++;
                    if (buildings.Read(slot).Phase != BuildingPhase.Active)
                    {
                        plannedHousing += definitions.Building(buildings.Read(slot).Definition).Definition.Housing;
                    }
                }
            }

            huts += Placing(context, BuildingRoles.Housing, out int placingHousing);
            plannedHousing += placingHousing;
            atMainTower = false;
            _highSite = false;
            int hut = -1;
            int training = -1;
            int trainingRank = 0;
            int trainingOwned = 0;
            int tower = -1;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                BuildingStats stats = definitions.Building(DefinitionIndex.FromInt(b));
                if (stats.IsUpgradeStage || stats.Has(BuildingRoles.LevelOnly) || !view.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(b)))
                {
                    continue;
                }

                if (stats.Has(BuildingRoles.Housing))
                {
                    if (hut < 0)
                    {
                        hut = b;
                    }
                }
                else if (stats.Has(BuildingRoles.Training))
                {
                    int unit = content.TrainsUnit(b);
                    if (unit >= 0 && !content.IsShaman(unit) && Count(context, b) > 0)
                    {
                        trainingOwned++;
                    }
                    else if (unit >= 0 && !content.IsShaman(unit) && _ai.Capabilities.Unit(unit) != Obtainability.Cannot)
                    {
                        int rank = ArmyMix.BuildRank(definitions.Unit(DefinitionIndex.FromInt(unit)).Role);
                        if (training < 0 || rank < trainingRank)
                        {
                            training = b;
                            trainingRank = rank;
                        }
                    }
                }
                else if (stats.Has(BuildingRoles.Garrison) && (tower < 0 || stats.Definition.WoodCost < definitions.Building(DefinitionIndex.FromInt(tower)).Definition.WoodCost))
                {
                    tower = b;
                }
            }

            _hutCount = huts; // _towerType = CheapestTower, set once per think (bridgehead and outposts use the same)
            int trainingHuts = TrainingHuts(context);
            int firstTrainingHuts = context.Parameters.Get(ids.TrainingAfterHuts);
            GrowingFirst = huts < trainingHuts && trainingHuts > firstTrainingHuts;
            // Growing first: one training building at trainingAfterHuts for a small army, the rest wait.
            if (!_hutsOnly && training >= 0 && (huts >= trainingHuts || (GrowingFirst && huts >= firstTrainingHuts && trainingOwned == 0)))
            {
                wish = training;
                return true;
            }

            // Another manager's ask (a vehicle hut) goes before more huts once the first ones stand: a growing tribe always
            // wants one more hut, and the ask would wait for ever.
            _hasSite = false;
            if (!_hutsOnly && huts >= trainingHuts && TryRequested(context, out wish))
            {
                return true;
            }

            ref readonly Simulation.Tribes.TribeEconomyState state = ref view.Tribes[context.Tribe];
            int free = view.Tribes.PeopleCap(context.Tribe) + plannedHousing - state.GrowthPeople;
            bool capped = state.MaxPopulation > 0 && view.Tribes.PeopleCap(context.Tribe) + plannedHousing >= state.MaxPopulation;
            if (hut >= 0 && !capped && free < context.Parameters.Get(ids.HutMargin) && huts < HousingCap)
            {
                wish = hut;
                return true;
            }

            _hasSite = false;
            if (_hutsOnly)
            {
                wish = -1;
                return false;
            }

            if (TryRequested(context, out wish))
            {
                return true;
            }

            if (tower >= 0 && training < 0 && huts >= trainingHuts && TryTowerSite(context, out _site))
            {
                wish = tower;
                _hasSite = true;
                _highSite = true;
                return true;
            }

            if (tower >= 0 && training < 0 && context.Parameters.Get(ids.MainTower) != 0 && layout.HasMainTower && Count(context, tower) == 0
                && huts >= trainingHuts)
            {
                wish = tower;
                atMainTower = true;
                return true;
            }

            if (tower >= 0 && training < 0 && huts >= trainingHuts && TryWatchTower(context, layout, out _site))
            {
                wish = tower;
                _hasSite = true;
                _highSite = true;
                return true;
            }

            if (hut >= 0 && !capped && huts < HutTarget)
            {
                wish = hut; // expansion: more huts until the adaptive target, whether housing runs short or not
                _expanding = true;
                return true;
            }

            wish = -1;
            return false;
        }

        /// <summary>
        /// Asks for one <paramref name="building"/> (another manager's need, e.g. a vehicle hut for Transport, plan F15.10):
        /// it is wished after training buildings and housing while none stands or is placed, until <paramref name="untilTick"/>.
        /// </summary>
        public void Request(int building, long untilTick)
        {
            int slot = 0;
            for (int i = 0; i < MaxRequests; i++)
            {
                if (_requested[i] == building)
                {
                    slot = i;
                    break;
                }

                if (_requestUntil[i] < _requestUntil[slot])
                {
                    slot = i;
                }
            }

            // All four held by other live asks: the one ending soonest gives way (its owner renews it while it needs it).
            _requestUntil[slot] = _requested[slot] == building ? Math.Max(_requestUntil[slot], untilTick) : untilTick;
            _requested[slot] = building;
        }

        // A live request whose building the tribe may build and has none of (any phase, or being placed).
        private bool TryRequested(in AiContext context, out int wish)
        {
            for (int i = 0; i < MaxRequests; i++)
            {
                int building = _requested[i];
                if (_requestUntil[i] > context.Tick && building >= 0 && building < context.View.Definitions.BuildingCount
                    && context.View.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(building)) && Count(context, building) == 0
                    && !IsPlacingKind(context, building))
                {
                    wish = building;
                    return true;
                }
            }

            wish = -1;
            return false;
        }

        private static bool IsPlacingKind(in AiContext context, int building)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Build && !tasks.At(slot).IsEnded && tasks.At(slot).DefinitionId == building)
                {
                    return true;
                }
            }

            return false;
        }

        // The first tower site of the defence plan with no own garrison building (any phase) or Build task near it.
        private bool TryTowerSite(in AiContext context, out CellCoord site)
        {
            DefencePlan plan = _ai.Defence;
            for (int i = 0; i < plan.TowerSiteCount; i++)
            {
                site = plan.TowerSite(i);
                if (!HasGarrisonNear(context, site, TowerCoverCells) && !IsPlacingNear(context, site, TowerCoverCells))
                {
                    return true;
                }
            }

            site = default;
            return false;
        }

        private bool HasGarrisonNear(in AiContext context, CellCoord site) => HasGarrisonNear(context, site, SiteTakenCells + SiteSearchCells);

        // An own tower (any phase but collapsing) within `cells` of `site`.
        private bool HasGarrisonNear(in AiContext context, CellCoord site, int cells)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord at = metrics.CellCenter(site);
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase != BuildingPhase.Collapsing
                    && IsTower(view, buildings.Read(slot).Definition)
                    && metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, at, cells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // A garrison building that is neither a hut nor a training building (huts and training buildings near the site do not count).
        private static bool IsTower(IWorldView view, DefinitionIndex definition)
        {
            BuildingStats stats = view.Definitions.Building(definition);
            return stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training);
        }

        private bool IsPlacingNear(in AiContext context, CellCoord cell, int cells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, AiTaskKind.Build) && tasks.At(slot).Phase == BuildTaskHandler.Placing
                    && metrics.IsWithinUnits(metrics.CellCenter(tasks.At(slot).TargetCell), metrics.CellCenter(cell), cells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // Own buildings of a definition (any phase but collapsing) plus Build tasks still placing it.
        private int Count(in AiContext context, int building)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            int count = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Definition.Value == building
                    && buildings.Read(slot).Phase != BuildingPhase.Collapsing)
                {
                    count++;
                }
            }

            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, AiTaskKind.Build) && tasks.At(slot).Phase != BuildTaskHandler.Building && tasks.At(slot).DefinitionId == building)
                {
                    count++;
                }
            }

            return count;
        }

        // Build tasks still placing a building with role; their housing in `housing`.
        private int Placing(in AiContext context, BuildingRoles role, out int housing)
        {
            MatchDefinitions definitions = context.View.Definitions;
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            housing = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!Mine(tasks, slot, AiTaskKind.Build) || tasks.At(slot).Phase == BuildTaskHandler.Building)
                {
                    continue;
                }

                BuildingStats stats = definitions.Building(DefinitionIndex.FromInt(tasks.At(slot).DefinitionId));
                if (stats.Has(role))
                {
                    count++;
                    housing += stats.Definition.Housing;
                }
            }

            return count;
        }

        // Own plans and sites, plus Build tasks still placing; huts among them into `huts`.
        private int OpenSites(in AiContext context, out int huts)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            MatchDefinitions definitions = context.View.Definitions;
            int count = 0;
            huts = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe
                    && (buildings.Read(slot).Phase == BuildingPhase.Plan || buildings.Read(slot).Phase == BuildingPhase.Construction))
                {
                    count++;
                    if (definitions.Building(buildings.Read(slot).Definition).Has(BuildingRoles.Housing))
                    {
                        huts++;
                    }
                }
            }

            huts += Placing(context, BuildingRoles.Housing, out _);
            return count + Placing(context, BuildingRoles.None, out _);
        }

        // ── Placing ──────────────────────────────────────────────────────────────────────────────────────────────────

        private bool TryPlace(in AiContext context, BaseLayout layout, int building, bool atMainTower)
        {
            if (!TryAnchor(context, layout, building, atMainTower, out CellCoord anchor, out int quarter))
            {
                NoSpotBuilding = building;
                NoSpotTick = context.Tick;
                return false;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            int count = PickBuilders(context, layout, metrics.CellCenter(anchor), BuildersFor(context, building));
            if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Build, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask created = ref context.Tasks.Get(task);
            created.TargetCell = anchor;
            created.DefinitionId = building;
            created.Quarter = quarter;
            created.Phase = BuildTaskHandler.Placing;
            MarkLane(context.View, building, anchor, quarter);
            Claim(context, task, count);
            return true;
        }

        // The main tower cell, else the best legal spot inside the build radius that is not avoided; the quarter facing the centre.
        private bool TryAnchor(in AiContext context, BaseLayout layout, int building, bool atMainTower, out CellCoord anchor, out int quarter)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            if (atMainTower && TryQuarter(context, layout, building, layout.MainTower, out quarter))
            {
                anchor = layout.MainTower;
                return true;
            }

            if (_hasSite)
            {
                return _highSite ? TryHighRing(context, layout, building, _site, TowerCoverCells, out anchor, out quarter)
                    : TryRing(context, layout, building, _site, SiteSearchCells, out anchor, out quarter);
            }

            if (context.View.Definitions.Building(DefinitionIndex.FromInt(building)).Has(BuildingRoles.Coastal) && TryQuay(context, out WorldCoord quay)
                && TryRing(context, layout, building, metrics.CellOf(quay), QuaySiteCells, out anchor, out quarter))
            {
                return true;
            }

            // Good ground (flat, not a narrow passage) first: an expansion hut round the outposts (the base spreads out), the
            // best listed spot, a ring round the centre, the outposts; else the best ground any of them gave.
            int uneven = context.Parameters.Get(context.Ai.MapParameters.UnevenWeight);
            int best = int.MaxValue;
            anchor = default;
            quarter = 0;
            if (_expanding && TryOutposts(context, layout, building, out CellCoord a, out int q, out int g) && Take(a, q, g, ref anchor, ref quarter, ref best)
                && SpotQuality.IsGood(g, uneven))
            {
                return true;
            }

            TribeMapFacts facts = context.TribeMap;
            for (int i = 0; i < facts.SpotCount(building); i++)
            {
                ref readonly BuildSpot spot = ref facts.SpotAt(building, i);
                if (spot.NeedsLevelling || IsBad(spot.Anchor, context.Tick) || IsPlacing(context, spot.Anchor) || !layout.IsWithin(metrics, metrics.CellCenter(spot.Anchor), layout.BuildRadius)
                    || !TryQuarter(context, layout, building, spot.Anchor, out q))
                {
                    continue;
                }

                // The list is sorted by score (ground included): its first legal spot is the best of it.
                g = SpotQuality.Penalty(context.View, MapFacts.LandLayer(context.View)?.Grid, building, spot.Anchor,
                    context.Parameters.Get(context.Ai.MapParameters.NarrowCells), uneven);
                if (Take(spot.Anchor, q, g, ref anchor, ref quarter, ref best)
                    && (SpotQuality.IsGood(g, uneven) || (g < SpotQuality.NarrowPenalty && layout.IsPreferred(metrics, spot.Anchor))))
                {
                    return true; // good ground, or a level maker's preferred zone on any ground but a passage (ai.base:addZone)
                }

                break;
            }

            // The listed spots are stale (taken since the last scan) or poor: a short ring search round the centre, then round the outposts.
            if (TryRing(context, layout, building, metrics.CellOf(layout.Centre), layout.BuildRadius, out a, out q, out g) && Take(a, q, g, ref anchor, ref quarter, ref best)
                && SpotQuality.IsGood(g, uneven))
            {
                return true;
            }

            // The reincarnation site's hub (buildAtSite): its area counts as own for placing, wherever the centre went.
            if (layout.HasSiteHub && TryRing(context, layout, building, layout.SiteHub, layout.SiteHubCells, out a, out q, out g)
                && Take(a, q, g, ref anchor, ref quarter, ref best) && SpotQuality.IsGood(g, uneven))
            {
                return true;
            }

            if (!_expanding && TryOutposts(context, layout, building, out a, out q, out g))
            {
                Take(a, q, g, ref anchor, ref quarter, ref best);
            }

            // A hut past the first BaseSites sites (more at once: strategy bible R3) takes good ground only: the extra huts
            // must not spill onto the paths; the base expands instead (NoSpot). With door lanes a narrow passage is a lane too:
            // any building waits for the base to grow (NoSpot expands it) before it takes one, while the base still can and for
            // at most NarrowWaitTicks.
            if (best != int.MaxValue && best >= SpotQuality.NarrowPenalty && _laneCells > 0 && layout.Expansion < MaxExpansion
                && layout.BuildRadius < context.Parameters.Get(context.Ai.OperationsParameters.MaxRadius))
            {
                if (_narrowSince < 0)
                {
                    _narrowSince = context.Tick;
                }

                if (context.Tick - _narrowSince < context.Clock.Ticks(NarrowWaitTicks))
                {
                    return false;
                }
            }
            else if (best != int.MaxValue)
            {
                _narrowSince = -1;
            }

            return best != int.MaxValue && ((!_strictGround && !_extraHut) || SpotQuality.IsGood(best, uneven));
        }

        // Keeps (cell, q) when its ground beats the best so far; true when kept.
        private static bool Take(CellCoord cell, int q, int ground, ref CellCoord anchor, ref int quarter, ref int best)
        {
            if (ground >= best)
            {
                return false;
            }

            best = ground;
            anchor = cell;
            quarter = q;
            return true;
        }

        // A legal anchor on square rings of FallbackStep round `middle`, up to `radius` cells and FallbackChecks tests: the first
        // on good ground (SpotQuality.IsGood), else the best by ground penalty and distance of the first MaxScored legal ones
        // (narrow or uneven only when nothing better).
        private bool TryRing(in AiContext context, BaseLayout layout, int building, CellCoord middle, int radius, out CellCoord anchor, out int quarter) =>
            TryRing(context, layout, building, middle, radius, out anchor, out quarter, out _);

        // As above; `ground` = the chosen anchor's SpotQuality penalty.
        private bool TryRing(in AiContext context, BaseLayout layout, int building, CellCoord middle, int radius, out CellCoord anchor, out int quarter, out int ground)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            AiMapParameters ids = context.Ai.MapParameters;
            int narrow = context.Parameters.Get(ids.NarrowCells);
            int uneven = context.Parameters.Get(ids.UnevenWeight);
            NavGrid land = MapFacts.LandLayer(context.View)?.Grid;
            long best = long.MaxValue;
            anchor = default;
            quarter = 0;
            ground = int.MaxValue;
            if (!IsBad(middle, context.Tick) && !IsPlacing(context, middle) && TryQuarter(context, layout, building, middle, out int q0))
            {
                ground = SpotQuality.Penalty(context.View, land, building, middle, narrow, uneven);
                anchor = middle;
                quarter = q0;
                if (SpotQuality.IsGood(ground, uneven))
                {
                    return true;
                }

                best = ground;
            }

            int checks = 0;
            int scored = 0;
            for (int ring = 1; ring * FallbackStep <= radius && checks < FallbackChecks; ring++)
            {
                int r = ring * FallbackStep;
                for (int side = 0; side < 8 * ring && checks < FallbackChecks; side++)
                {
                    int dx = RingX(side, ring) * FallbackStep;
                    int dz = RingZ(side, ring) * FallbackStep;
                    CellCoord cell = metrics.WrapCell(middle.X + dx, middle.Z + dz);
                    if (Math.Abs(dx) > r || Math.Abs(dz) > r || IsBad(cell, context.Tick) || IsPlacing(context, cell))
                    {
                        continue;
                    }

                    checks++;
                    if (!TryQuarter(context, layout, building, cell, out int q))
                    {
                        continue;
                    }

                    if (++scored > MaxScored)
                    {
                        return best != long.MaxValue;
                    }

                    int here = SpotQuality.Penalty(context.View, land, building, cell, narrow, uneven);
                    long total = here + ((long)r * RingCellCost);
                    if (total < best)
                    {
                        best = total;
                        anchor = cell;
                        quarter = q;
                        ground = here;
                    }

                    if (SpotQuality.IsGood(here, uneven))
                    {
                        return true;
                    }
                }
            }

            return best != long.MaxValue;
        }

        // Position `side` of the square ring `ring` (8 x ring cells round the centre), in ring steps.
        private static int RingX(int side, int ring)
        {
            int edge = 2 * ring;
            int leg = side / edge;
            int along = (side % edge) - ring;
            if (leg == 0)
            {
                return along;
            }

            if (leg == 1)
            {
                return ring;
            }

            if (leg == 2)
            {
                return -along;
            }

            return -ring;
        }

        private static int RingZ(int side, int ring)
        {
            int edge = 2 * ring;
            int leg = side / edge;
            int along = (side % edge) - ring;
            if (leg == 0)
            {
                return -ring;
            }

            if (leg == 1)
            {
                return along;
            }

            if (leg == 2)
            {
                return ring;
            }

            return -along;
        }

        // The legal quarter, not covering an own door lane (doorLane), whose own lane is free (when one is) and whose door
        // looks most towards the base centre.
        private bool TryQuarter(in AiContext context, BaseLayout layout, int building, CellCoord anchor, out int quarter)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(building));
            if (stats.Has(BuildingRoles.Coastal) && !context.Map.OpensToSea(view, metrics.CellCenter(anchor)) && !TryQuay(context, out _))
            {
                quarter = -1;
                return false; // a boathouse on a lake with no way to other land
            }

            FootprintStats footprint = stats.Footprint;
            if (layout.ZoneCount > 0 && layout.IsForbidden(metrics, anchor, footprint.RadiusCells(0)))
            {
                quarter = -1;
                return false; // a level maker's or script's forbidden zone (ai.base:addZone)
            }

            NavGrid land = _laneCells > 0 ? MapFacts.LandLayer(view)?.Grid : null;
            WorldOffset toCentre = metrics.Offset(metrics.CellCenter(anchor), layout.Centre);
            long best = long.MinValue;
            bool bestFree = false;
            quarter = -1;
            for (int q = 0; q < 4; q++)
            {
                if (CoversLane(view, building, anchor, q) || !view.Placement.Check(new PlacementQuery(DefinitionIndex.FromInt(building), context.Tribe, anchor, q)).Ok)
                {
                    continue;
                }

                bool free = LaneIsFree(view, land, building, anchor, q);
                WorldOffset door = footprint.Entrance(q);
                long facing = ((long)door.RawX * toCentre.RawX) + ((long)door.RawZ * toCentre.RawZ);
                if ((free && !bestFree) || (free == bestFree && facing > best))
                {
                    best = facing;
                    bestFree = free;
                    quarter = q;
                }
            }

            return quarter >= 0;
        }

        // ── Builders ─────────────────────────────────────────────────────────────────────────────────────────────────

        private int BuildersFor(in AiContext context, int building)
        {
            int wanted = context.Parameters.Get(_ai.OperationsParameters.BuildersPerSite);
            if (wanted > 0)
            {
                return Math.Min(wanted, _builders.Length);
            }

            int max = context.View.Definitions.Building(DefinitionIndex.FromInt(building)).Definition.MaxBuilders;
            return Math.Min(Math.Max(1, max / 2), _builders.Length);
        }

        // Up to `wanted` free braves nearest to `at` into _builders (idle, unclaimed, within the defence radius): braves
        // outside first, then braves resting in own huts (an order brings them out; the economy houses most idle braves, so
        // without them sites wait for minutes with no builder).
        private int PickBuilders(in AiContext context, BaseLayout layout, WorldCoord at, int wanted)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            OwnUnits own = context.Units;
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave, Resting = true, WoodCarriers = true };
            int land = context.Map.LandmassOf(context.View, at);
            bool abroad = land >= 0 && land != HomeLand.Mass(context, layout); // at a second settlement: whoever is on that land
            int count = 0;
            while (count < wanted)
            {
                int best = -1;
                long bestDistance = long.MaxValue;
                for (int i = 0; i < own.Count; i++)
                {
                    ref readonly OwnUnit unit = ref own.At(i);
                    if (!own.Matches(i, in query, context.Claims) || Picked(unit.Id, count) || (!abroad && !layout.IsInBase(metrics, unit.Position))
                        || (land >= 0 && context.Map.LandmassOf(context.View, unit.Position) != land))
                    {
                        continue;
                    }

                    // Outside first, then resting (strictly), nearest first within each.
                    long distance = metrics.DistanceUnits(unit.Position, at);
                    if (unit.Place == OwnUnitPlace.Resting)
                    {
                        distance += int.MaxValue;
                    }

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = i;
                    }
                }

                if (best < 0)
                {
                    break;
                }

                _builders[count++] = own.At(best).Id;
            }

            return count;
        }

        private bool Picked(EntityId id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_builders[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private void Claim(in AiContext context, AiTaskId task, int count)
        {
            for (int i = 0; i < count; i++)
            {
                context.Claims.TryClaim(_builders[i], ClaimOwner.ForTask(task));
            }
        }

        // ── Helpers ──────────────────────────────────────────────────────────────────────────────────────────────────

        private bool Mine(AiTaskStore tasks, int slot, AiTaskKind kind) =>
            tasks.IsUsed(slot) && tasks.At(slot).Kind == kind && tasks.At(slot).OriginKind == AiTaskOriginKind.Module && tasks.At(slot).OriginId == Id.Value;

        private bool HasTaskOn(in AiContext context, EntityId building)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && (tasks.At(slot).Kind == AiTaskKind.Build || tasks.At(slot).Kind == AiTaskKind.Repair)
                    && tasks.At(slot).TargetEntity == building)
                {
                    return true;
                }
            }

            return false;
        }

        // An anchor a Build task is still placing on (its plan is not there yet, so the rules cannot see it).
        private bool IsPlacing(in AiContext context, CellCoord cell)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, AiTaskKind.Build) && tasks.At(slot).Phase == BuildTaskHandler.Placing
                    && metrics.IsWithinUnits(metrics.CellCenter(tasks.At(slot).TargetCell), metrics.CellCenter(cell), PlaceMatchCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        private void MarkBad(CellCoord cell, long until)
        {
            _badCells[_badNext] = cell;
            _badUntil[_badNext] = until;
            _badNext = (_badNext + 1) % BadSpots;
        }

        private bool IsBad(CellCoord cell, long tick)
        {
            for (int i = 0; i < BadSpots; i++)
            {
                if (_badUntil[i] > tick && _badCells[i] == cell)
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class ConstructionFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new ConstructionModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_strictGround);
            writer.Add(BridgeheadPending);
            writer.AddArray(_badCells);
            writer.AddArray(_badUntil);
            writer.AddArray(_builders);
            writer.Add(_badNext);
            writer.Add(_hasSite);
            writer.Add(_alarmed);
            writer.Add(_hutsOnly);
            writer.Add(_extraHut);
            writer.Add(NoSpotBuilding);
            writer.AddArray(_requested);
            writer.Add(_lastExpandTick);
            writer.AddArray(_requestUntil);
            writer.Add(NoSpotTick);
            writer.Add(_site);
            writer.Add((byte)Wait);
            writer.Add(GrowingFirst);
            writer.AddArray(_lane);
            writer.Add(_laneStamp);
            writer.Add(_laneCells);
            writer.Add(_narrowSince);
            writer.AddArray(_frontier);
            writer.AddArray(_frontierScore);
            writer.Add(_towerType);
            writer.Add(_hutCount);
            writer.Add(_expanding);
            writer.Add(_outpostFailedTick);
            writer.Add(_outpostTick);
            writer.Add(OutpostsPlaced);
            writer.Add(_enemyBases.Length);
            for (int i = 0; i < _enemyBases.Length; i++)
            {
                writer.Add(_enemyBases[i]);
            }

            writer.Add(_enemyBaseCount);
            writer.Add(_landVersion);
            writer.Add(_landHome);
            writer.Add(_landCells);
            writer.Add(HutTarget);
            writer.Add(HutCapNow);
            writer.Add(HousingCap);
            writer.Add(_highSite);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _quayTick = -1;
            _strictGround = reader.ReadBool();
            BridgeheadPending = reader.ReadBool();
            reader.ReadArray(_badCells.AsSpan());
            reader.ReadArray(_badUntil.AsSpan());
            reader.ReadArray(_builders.AsSpan());
            _badNext = reader.ReadInt();
            _hasSite = reader.ReadBool();
            _alarmed = reader.ReadBool();
            _hutsOnly = reader.ReadBool();
            _extraHut = reader.ReadBool();
            NoSpotBuilding = reader.ReadInt();
            reader.ReadArray(_requested.AsSpan());
            _lastExpandTick = reader.ReadLong();
            reader.ReadArray(_requestUntil.AsSpan());
            NoSpotTick = reader.ReadLong();
            _site = reader.ReadCellCoord();
            Wait = (Populous.AI.AiWait)reader.ReadByte();
            GrowingFirst = reader.ReadBool();
            reader.ReadArray(ref _lane, 1 << 24);
            _laneStamp = reader.ReadInt();
            _laneCells = reader.ReadInt();
            _narrowSince = reader.ReadLong();
            reader.ReadArray(_frontier.AsSpan());
            reader.ReadArray(_frontierScore.AsSpan());
            _towerType = reader.ReadInt();
            _hutCount = reader.ReadInt();
            _expanding = reader.ReadBool();
            _outpostFailedTick = reader.ReadLong();
            _outpostTick = reader.ReadLong();
            OutpostsPlaced = reader.ReadInt();
            reader.ExpectCount(_enemyBases.Length);
            for (int i = 0; i < _enemyBases.Length; i++)
            {
                _enemyBases[i] = reader.ReadWorldCoord();
            }

            _enemyBaseCount = reader.ReadInt();
            _landVersion = reader.ReadInt();
            _landHome = reader.ReadInt();
            _landCells = reader.ReadInt();
            HutTarget = reader.ReadInt();
            HutCapNow = reader.ReadInt();
            HousingCap = reader.ReadInt();
            _highSite = reader.ReadBool();
        }
    }
}
