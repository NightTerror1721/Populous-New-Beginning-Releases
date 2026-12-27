using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Units;
using Populous.Simulation.Terrain;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Terrain manager, first part (plan F15.9b, design module <c>terrain</c>): land bridges. Every 32 turns it keeps
    /// up to <c>maxTerrainPlans</c> plans. A plan wants a charge of the land bridge (Spells' charge plan), then sends the free
    /// shaman to the cast spot (a <see cref="AiTaskKind.Bridge"/> task: walk, then cast at the target), then lets the land settle
    /// (<see cref="SettleTicks"/>), waits for a fresh map analysis and checks that the goal is now reachable on foot from the base; a failed cast or check is tried
    /// <see cref="MaxTries"/> times, then left for <see cref="RetryTicks"/>. Plans come from the tribe's Bridge sites (level
    /// or script: when it has any, it bridges only there) or, with none and <c>bridges</c> above 0, from MapFacts links when
    /// no standing enemy base is reachable on foot: the shortest no-tower link from the base's land mass to the nearest
    /// enemy base's. Cuts, swamps, flatten, repairs, passes, towers and bridges to new land come later.
    /// </summary>
    public sealed partial class TerrainModule : IAiModule, Ports.ITerrainPlanner
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new TerrainFactory();

        /// <summary><see cref="TerrainPlan.Site"/> of a route plan the Military route planner asked for (not an own pick: not capped).</summary>
        public const int RouteSite = -2;

        /// <summary>Added to a land mass for the key of a rescue bridge (its own key space: an attack bridge to the same mass is another plan).</summary>
        public const int RescueKey = 0x800000;

        /// <summary>Plans held at most (the cap of <c>maxTerrainPlans</c>).</summary>
        public const int MaxPlans = 4;

        /// <summary>Casts a plan tries before it is left.</summary>
        public const int MaxTries = 3;

        /// <summary>Ticks before a failed goal or site is planned again (2 minutes).</summary>
        public const long RetryTicks = 48 * 120;

        /// <summary>Ticks after a cast before the check starts waiting for a fresh map analysis (10 seconds: the land rises
        /// meanwhile, and an analysis published in between, such as a resource rerun, would not see it).</summary>
        public const long SettleTicks = 48 * 10;

        /// <summary>Ticks a cast waits for a fresh map analysis before it is checked anyway (30 seconds).</summary>
        public const long VerifyTicks = 48 * 30;

        /// <summary>Cells of walk one cell of water to bridge is worth when picking a link.</summary>
        public const int GapWeight = 4;

        /// <summary>Ticks a charge want runs ahead (it is renewed every think).</summary>
        public const long WantTicks = 48 * 60;

        private readonly TribeAi _ai;
        private readonly TerrainPlan[] _plans = new TerrainPlan[MaxPlans];
        private readonly int[] _failedKey = new int[MaxPlans];
        private readonly long[] _failedUntil = new long[MaxPlans];
        private readonly long[] _spellsFor = new long[5];
        private bool _found;
        private int _planCount;

        private TerrainModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Terrain;

        /// <inheritdoc />
        public int PeriodTurns => 32;

        /// <summary>Plans under way.</summary>
        public int PlanCount => _planCount;

        /// <summary>Plan <paramref name="index"/> (0 … <see cref="PlanCount"/> − 1).</summary>
        public ref readonly TerrainPlan PlanAt(int index) => ref _plans[index];

        /// <summary>Successful terrain casts checked so far.</summary>
        public int Succeeded { get; private set; }

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            if (!_found)
            {
                FindSpells();
            }

            if (!(context.Ai.Ports.Spells is ISpellPlanner spells) || !_ai.Base.HasCentre || context.Map.Version == 0)
            {
                return;
            }

            for (int i = _planCount - 1; i >= 0; i--)
            {
                if (!Advance(ref _plans[i], context, spells))
                {
                    Drop(i);
                }
            }

            if (SpellFor(TerrainUse.Bridge, context, spells) >= 0)
            {
                PlanBridges(context, spells);
            }

            PlanWarCrossing(context);

            PlanCut(context, spells);
            PlanSwamp(context, spells);
            PlanFlatten(context, spells);
        }

        // TerrainWar (strategist goal): the crossing to the target's base is made ahead of the waves, one hop of the
        // chain at a time, while the cheapest route there is a land bridge.
        private void PlanWarCrossing(in AiContext context)
        {
            Strategy.StrategyState strategy = _ai.StrategyState;
            if (!strategy.Active || !strategy.HasMilitaryGoal || strategy.MilitaryGoal != Data.AI.AiGoal.TerrainWar || strategy.Target.IsNeutral)
            {
                return;
            }

            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Use == TerrainUse.Bridge)
                {
                    return; // one crossing at a time: no new route search while it is under way
                }
            }

            Knowledge.EnemyEstimate estimate = _ai.Knowledge.Estimate(strategy.Target, context.Tick, context.View.Map.Metrics);
            if (estimate.HasBase && RoutePlanner.TryPlan(context, HomeLand.Point(context, _ai.Base), estimate.BaseCentre, strategy.Target, out RoutePlan route)
                && route.Mode == AttackMode.Bridge && RequestBridge(context, route.Link, estimate.BaseCentre))
            {
                WarCrossings++;
            }
        }

        // One step of a plan; false when it is over (done, failed for good or no longer needed).
        private bool Advance(ref TerrainPlan plan, in AiContext context, ISpellPlanner spells)
        {
            switch (plan.Phase)
            {
                case TerrainPlanPhase.Charging:
                    if (IsChecked(plan.Use) && Achieved(plan, context))
                    {
                        return false; // someone else's cast, or the map changed
                    }

                    if (!spells.CanHave(context, plan.Spell))
                    {
                        return false;
                    }

                    if (!spells.HoldsCharge(context, plan.Spell))
                    {
                        spells.Want(plan.Spell, 1, context.Tick + context.Clock.Ticks(WantTicks), _ai.Valuation.ManaCost(plan.Spell) * 2L, Id);
                        return true;
                    }

                    if (TrySend(ref plan, context))
                    {
                        plan.Phase = TerrainPlanPhase.Casting;
                        plan.Since = context.Tick;
                    }

                    return true;
                case TerrainPlanPhase.Casting:
                    return true; // OnTaskEnded moves it on
                case TerrainPlanPhase.Settling:
                    if (context.Tick - plan.Since >= context.Clock.Ticks(SettleTicks))
                    {
                        plan.Phase = TerrainPlanPhase.Verifying;
                        plan.CastVersion = context.Map.Version;
                        plan.Since = context.Tick;
                    }

                    return true;
                default:
                    // Reachable reads the live regions too, so a standing bridge succeeds at once (no second cast while
                    // the map snapshot lags).
                    if (Achieved(plan, context))
                    {
                        Succeeded++;
                        Finish(plan, context, true);
                        return false;
                    }

                    if (context.Map.Version == plan.CastVersion && context.Tick - plan.Since < context.Clock.Ticks(VerifyTicks))
                    {
                        return true;
                    }

                    return Retry(ref plan, context);
            }
        }

        // The free, unhurt shaman walks to the spot and casts (a Tactic task of this module).
        private bool TrySend(ref TerrainPlan plan, in AiContext context)
        {
            IWorldView view = context.View;
            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (shaman.IsNone || !context.Claims.IsFree(shaman) || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            bool stranded = ShamanModule.IsStranded(context, her.Transform.Position);
            bool rescue = plan.Use == TerrainUse.Bridge && plan.Key >= RescueKey;
            if (stranded && !rescue)
            {
                return false; // she cannot walk to a spot on the home side: only her rescue bridge takes her
            }

            // In her station tower is fine: idle she waits there (ShamanModule), free for casts; the walk takes her out.
            bool hurt = CastTaskHandler.IsHurt(in her, context) && !stranded;
            bool housed = her.InBuilding && !ShamanModule.InStationTower(context, in her);
            if (!LifeMachine.CanTakeOrders(in her) || her.InVehicle || housed || CastTaskHandler.IsCasting(in her) || hurt
                || !context.Ai.TryCreateTask(TaskKind(plan.Use), AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = plan.Target;
            cast.TargetCell = plan.Spot;
            if (plan.HasSpot)
            {
                cast.CastMode = CastTaskHandler.WalkFirst; // else the simulation walks her into range
            }

            cast.DefinitionId = plan.Spell;
            context.Claims.TryClaim(shaman, ClaimOwner.ForTask(task));
            plan.Task = task;
            return true;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            for (int i = 0; i < _planCount; i++)
            {
                ref TerrainPlan plan = ref _plans[i];
                if (plan.Phase != TerrainPlanPhase.Casting || plan.Task != task.Id)
                {
                    continue;
                }

                plan.Task = default;
                plan.Since = context.Tick;
                plan.Tries++; // every attempt counts (a retreat or cancel too), so a plan never loops for ever
                if (task.Status == AiTaskStatus.Succeeded && IsChecked(plan.Use))
                {
                    plan.Phase = TerrainPlanPhase.Settling;
                }
                else if (task.Status == AiTaskStatus.Succeeded)
                {
                    Succeeded++; // a swamp or a flatten: nothing to check on the map
                    Finish(plan, context, true);
                    Drop(i);
                }
                else if (!Retry(ref plan, context))
                {
                    Drop(i);
                }

                return;
            }
        }

        // Another cast after a failed one, or the plan is left (false) and its goal or site waits RetryTicks.
        private bool Retry(ref TerrainPlan plan, in AiContext context)
        {
            if (plan.Tries < MaxTries)
            {
                plan.Phase = TerrainPlanPhase.Charging;
                plan.Since = context.Tick;
                return true;
            }

            Finish(plan, context, false);
            return false;
        }

        private void Finish(in TerrainPlan plan, in AiContext context, bool worked)
        {
            if (plan.Site >= 0 && plan.Site < _siteCount)
            {
                ref TerrainSite site = ref _sites[plan.Site];
                if (worked && site.Mode == TerrainSiteMode.Once)
                {
                    site.Spent = true;
                }
                else if (!worked)
                {
                    site.RetryTick = context.Tick + context.Clock.Ticks(RetryTicks);
                }

                return;
            }

            if (worked && plan.Use == TerrainUse.Swamp)
            {
                RememberSwamp(plan.Target, context.Tick);
            }

            if (worked && plan.Use == TerrainUse.Flatten)
            {
                _lastFlatten = context.Tick; // Construction's older "no spot" is stale now
            }

            if (!worked)
            {
                int slot = 0;
                for (int i = 1; i < MaxPlans; i++)
                {
                    if (_failedUntil[i] < _failedUntil[slot])
                    {
                        slot = i;
                    }
                }

                _failedKey[slot] = KeyOf(plan.Use, plan.Key);
                _failedUntil[slot] = context.Tick + context.Clock.Ticks(RetryTicks);
            }
        }

        private void Drop(int index)
        {
            _plans[index] = _plans[--_planCount];
            _plans[_planCount] = default;
        }

        // Repairs of cuts (own plans), then sites (only they, when the tribe has Bridge sites). Attack bridges come from the
        // Military route planner (RequestBridge).
        private void PlanBridges(in AiContext context, ISpellPlanner spells)
        {
            if (HasRoomForOwn(context) && context.Parameters.Get(_ai.TerrainParameters.RepairCuts) != 0)
            {
                PlanRepair(context, spells);
            }

            if (HasSites(TerrainUse.Bridge))
            {
                PlanSiteBridges(context, spells);
            }
        }

        /// <summary>The cheapest land bridge spell the tribe can charge or holds (−1: none).</summary>
        public int BridgeSpell(in AiContext context, ISpellPlanner spells)
        {
            if (!_found)
            {
                FindSpells();
            }

            return SpellFor(TerrainUse.Bridge, context, spells);
        }

        /// <summary>The cheapest spell that raises land out of the sea (a volcano) the tribe can charge or holds (−1: none).</summary>
        public int RaiseSpell(in AiContext context, ISpellPlanner spells)
        {
            AiContentIndex content = _ai.Shared.Content;
            long mask = 0;
            for (int spell = 0; spell < content.SpellCount && spell <= SpellsModule.MaxPlannedSpell; spell++)
            {
                if (IsRaise(spell))
                {
                    mask |= 1L << spell;
                }
            }

            return Cheapest(mask, context, spells);
        }

        /// <summary>True if the tribe can have a spell for <paramref name="use"/> (a tactic's needs).</summary>
        public bool CanUse(TerrainUse use, in AiContext context, ISpellPlanner spells)
        {
            if (!_found)
            {
                FindSpells();
            }

            return SpellFor(use, context, spells) >= 0;
        }

        /// <summary>Thinks in which a TerrainWar crossing was asked for (or was under way).</summary>
        public int WarCrossings { get; private set; }

        /// <summary>True while a bridge towards <paramref name="landmass"/> failed lately (the route planner leaves it out).</summary>
        public bool IsBridgeFailed(int landmass, long tick) => IsFailed(TerrainUse.Bridge, landmass, tick);

        /// <summary>
        /// A route bridge for the Military route planner (plan F15.9b-c): over MapFacts link <paramref name="link"/> so that
        /// <paramref name="goal"/> becomes reachable on foot (a chain's first hop: its landing point on the islet). With Bridge sites the AI bridges only there (true while one is
        /// planned towards that land mass). Not capped by <c>maxTerrainPlans</c> (the wave asks). True when a plan is under way.
        /// </summary>
        public bool RequestBridge(in AiContext context, int link, WorldCoord goal)
        {
            if (!(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return false;
            }

            MapFacts map = context.Map;
            if (link < 0 || link >= map.LinkCount)
            {
                return false;
            }

            // A chain's first hop lands on an islet: that hop is the plan (its land mass and landing point), the next is
            // asked for once it stands.
            ref readonly TerrainLink hop = ref map.LinkAt(link);
            int mass = hop.To;
            bool raise = hop.Kind == TerrainLinkKind.RaiseStep;
            if (raise)
            {
                goal = hop.Target; // a step raises land in the water: done once land stands there (Achieved)
            }
            else if (mass != map.LandmassOf(context.View, goal))
            {
                goal = hop.Target;
            }

            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Use == TerrainUse.Bridge && _plans[i].Key == mass)
                {
                    return true;
                }
            }

            int spell = raise ? RaiseSpell(context, spells) : BridgeSpell(context, spells);
            if (HasSites(TerrainUse.Bridge) || spell < 0 || _planCount >= MaxPlans
                || IsFailed(TerrainUse.Bridge, mass, context.Tick))
            {
                return false;
            }

            // A raise step's volcano wrecks what stands round its point: never with an own building's centre within its
            // effect radius (the danger radius, or flatten's footprint slack, refused every step on small islands).
            if (raise && OwnBuildingWithin(context, hop.Target, _ai.Shared.Content.Spell(spell).Effect.RadiusCells))
            {
                return false;
            }

            ref readonly TerrainLink chosen = ref map.LinkAt(link);
            Add(TerrainUse.Bridge, spell, chosen.Target, true, context.View.Map.Metrics.CellOf(chosen.Cast), goal, mass, RouteSite, context);
            return true;
        }

        /// <summary>
        /// A land bridge home for a stranded shaman: over MapFacts link <paramref name="link"/>, cast from her land mass (the
        /// link's From + <see cref="RescueKey"/>, the plan's key) onto the base's, done once the base centre reaches
        /// <paramref name="shaman"/> on foot. With Bridge sites the AI bridges only there. True when a plan is under way.
        /// </summary>
        public bool RequestRescueBridge(in AiContext context, int link, WorldCoord shaman)
        {
            MapFacts map = context.Map;
            if (!(context.Ai.Ports.Spells is ISpellPlanner spells) || link < 0 || link >= map.LinkCount)
            {
                return false;
            }

            ref readonly TerrainLink hop = ref map.LinkAt(link);
            int mass = RescueKey + hop.From;
            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Use == TerrainUse.Bridge && _plans[i].Key == mass)
                {
                    return true;
                }
            }

            int spell = BridgeSpell(context, spells);
            if (HasSites(TerrainUse.Bridge) || spell < 0 || _planCount >= MaxPlans || IsFailed(TerrainUse.Bridge, mass, context.Tick))
            {
                return false;
            }

            Add(TerrainUse.Bridge, spell, hop.Target, true, context.View.Map.Metrics.CellOf(hop.Cast), shaman, mass, RouteSite, context);
            return true;
        }

        // The land bridge from land mass from to land mass to that needs no tower with the least cost: the walk from home to
        // its cast spot plus GapWeight × the water it crosses, in cells; −1 when none.
        internal static int BestLink(MapFacts map, MapMetrics metrics, WorldCoord home, int from, int to)
        {
            int best = -1;
            long bestCost = long.MaxValue;
            if (from < 0 || to < 0 || from == to)
            {
                return best;
            }

            for (int i = 0; i < map.LinkCount; i++)
            {
                ref readonly TerrainLink link = ref map.LinkAt(i);
                if (link.Kind != TerrainLinkKind.LandBridge || link.From != from || link.To != to || link.NeedsTower)
                {
                    continue;
                }

                long cost = (metrics.DistanceUnits(home, link.Cast) / MapMetrics.UnitsPerCell) + ((long)GapWeight * link.GapCells);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = i;
                }
            }

            return best;
        }

        private bool IsFailed(TerrainUse use, int key, long tick)
        {
            int full = KeyOf(use, key);
            for (int i = 0; i < MaxPlans; i++)
            {
                if (_failedKey[i] == full && _failedUntil[i] > tick)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsPlanned(TerrainUse use, int key)
        {
            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Site < 0 && _plans[i].Use == use && _plans[i].Key == key)
                {
                    return true;
                }
            }

            return false;
        }

        // Plans of its own (not for a site nor a route): what maxTerrainPlans caps.
        private int OwnPlans()
        {
            int count = 0;
            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Site == -1)
                {
                    count++;
                }
            }

            return count;
        }

        // A failed-list key: the use in the top bits, the plan's key below (land mass, choke, coarse cell, building type).
        private static int KeyOf(TerrainUse use, int key) => ((int)use << 24) | (key & 0xFFFFFF);

        private void Add(TerrainUse use, int spell, WorldCoord target, bool hasSpot, CellCoord spot, WorldCoord goal, int key, int site, in AiContext context)
        {
            _plans[_planCount++] = new TerrainPlan
            {
                Use = use,
                Phase = TerrainPlanPhase.Charging,
                Spell = spell,
                Target = target,
                HasSpot = hasSpot,
                Spot = spot,
                Goal = goal,
                Key = key,
                Site = site,
                Since = context.Tick,
            };
        }

        // Whether a use is checked on a fresh map analysis (bridges and cuts change what is reachable on foot).
        private static bool IsChecked(TerrainUse use) => use == TerrainUse.Bridge || use == TerrainUse.Cut;

        // A bridge worked when its goal is reachable on foot from the base; a cut when it is not.
        private bool Achieved(in TerrainPlan plan, in AiContext context)
        {
            if (plan.Use == TerrainUse.Bridge && IsRaise(plan.Spell))
            {
                return !IsSea(context.View, plan.Target); // a raise step: done once land stands at its point (the cone may be too steep to walk)
            }

            bool reachable = context.Map.Reachable(context.View, HomeLand.Point(context, _ai.Base), plan.Goal, MoveDomain.Foot);
            if (plan.Use == TerrainUse.Cut)
            {
                return !reachable;
            }

            return reachable;
        }

        // Whether spell raises land out of the sea (terrain use raise: the volcano).
        private bool IsRaise(int spell) => spell >= 0 && spell < _ai.Shared.Content.SpellCount
            && (_ai.Shared.Content.Spell(spell).TerrainUses & AiTerrainUses.Raise) != 0;

        private static bool IsSea(IWorldView view, WorldCoord at) =>
            ShoreShapes.ClassOf(view.Map.Cells[view.Map.Metrics.CellOf(at)].Shore) == TerrainClass.Sea;

        private static AiTaskKind TaskKind(TerrainUse use)
        {
            switch (use)
            {
                case TerrainUse.Pass:
                    return AiTaskKind.Pass;
                case TerrainUse.Cut:
                    return AiTaskKind.Cut;
                case TerrainUse.Swamp:
                    return AiTaskKind.Swamp;
                case TerrainUse.Flatten:
                    return AiTaskKind.Flatten;
                default:
                    return AiTaskKind.Bridge;
            }
        }

        // For each use, the spells whose ai block lists it (indices up to 63).
        private void FindSpells()
        {
            AiContentIndex content = _ai.Shared.Content;
            for (int spell = 0; spell < content.SpellCount && spell <= SpellsModule.MaxPlannedSpell; spell++)
            {
                for (int use = 0; use < _spellsFor.Length; use++)
                {
                    if ((content.Spell(spell).TerrainUses & (AiTerrainUses)(1 << use)) != 0)
                    {
                        _spellsFor[use] |= 1L << spell;
                    }
                }
            }

            _found = true;
        }

        // The cheapest spell for a use the tribe can charge or holds a charge of (−1: none).
        private int SpellFor(TerrainUse use, in AiContext context, ISpellPlanner spells) => Cheapest(_spellsFor[(int)use], context, spells);

        // The cheapest spell of mask the tribe can charge or holds a charge of (−1: none).
        private int Cheapest(long mask, in AiContext context, ISpellPlanner spells)
        {
            int best = -1;
            for (int spell = 0; mask != 0 && spell <= SpellsModule.MaxPlannedSpell; spell++)
            {
                long bit = 1L << spell;
                if ((mask & bit) == 0)
                {
                    continue;
                }

                mask &= ~bit;
                if (spells.CanHave(context, spell) && (best < 0 || _ai.Valuation.ManaCost(spell) < _ai.Valuation.ManaCost(best)))
                {
                    best = spell;
                }
            }

            return best;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_planCount);
            for (int i = 0; i < _planCount; i++)
            {
                _plans[i].AppendTo(ref hasher);
            }

            for (int i = 0; i < MaxPlans; i++)
            {
                hasher.Add(_failedKey[i]);
                hasher.Add(_failedUntil[i]);
            }

            hasher.Add(Succeeded);
            hasher.Add(WarCrossings);
            AppendSitesTo(ref hasher);
            AppendUsesTo(ref hasher);
        }

        private sealed class TerrainFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new TerrainModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_plans.Length);
            for (int i = 0; i < _plans.Length; i++)
            {
                _plans[i].WriteState(writer);
            }

            writer.AddArray(_failedKey);
            writer.AddArray(_failedUntil);
            writer.AddArray(_spellsFor);
            writer.Add(_found);
            writer.Add(_planCount);
            writer.Add(Succeeded);
            writer.Add(WarCrossings);
            writer.Add(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].WriteState(writer);
            }

            writer.Add(_siteCount);
            writer.Add(_swampAt.Length);
            for (int i = 0; i < _swampAt.Length; i++)
            {
                writer.Add(_swampAt[i]);
            }

            writer.AddArray(_swampUntil);
            writer.Add(_lastFlatten);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ExpectCount(_plans.Length);
            for (int i = 0; i < _plans.Length; i++)
            {
                _plans[i].ReadState(reader);
            }

            reader.ReadArray(_failedKey.AsSpan());
            reader.ReadArray(_failedUntil.AsSpan());
            reader.ReadArray(_spellsFor.AsSpan());
            _found = reader.ReadBool();
            _planCount = reader.ReadInt();
            Succeeded = reader.ReadInt();
            WarCrossings = reader.ReadInt();
            reader.ExpectCount(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].ReadState(reader);
            }

            _siteCount = reader.ReadInt();
            reader.ExpectCount(_swampAt.Length);
            for (int i = 0; i < _swampAt.Length; i++)
            {
                _swampAt[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_swampUntil.AsSpan());
            _lastFlatten = reader.ReadLong();
        }
    }
}
