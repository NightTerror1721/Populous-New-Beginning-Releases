using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spells;
using Populous.Simulation.Worship;

namespace Populous.AI.Operations
{
    /// <summary>Economy's trips out of the base: worship at sites and wildmen conversion.</summary>
    public sealed partial class EconomyModule
    {
        /// <summary>Most wildmen looked at for one conversion choice.</summary>
        public const int MaxWild = 64;

        /// <summary>Wildmen groups remembered out of sight.</summary>
        public const int MaxWildMemory = 16;

        /// <summary>How long a wildmen group seen is remembered, in ticks (3 min).</summary>
        public const long WildMemoryTicks = 48 * 180;

        /// <summary>How far ahead the asked convert charge's deadline rolls, in ticks (1 min).</summary>
        public const long ConvertWantTicks = 48 * 60;

        /// <summary>What one asked convert charge is worth to the charge plan, in ME.</summary>
        public const long ConvertWantValue = 200;

        private const int WildGroupCells = 3;
        private readonly WorldCoord[] _wild = new WorldCoord[MaxWild];
        private readonly int[] _wildWeight = new int[MaxWild];
        private readonly WorldCoord[] _wildMemory = new WorldCoord[MaxWildMemory];
        private readonly long[] _wildMemoryTick = new long[MaxWildMemory];
        private readonly int[] _wildMemoryWeight = new int[MaxWildMemory];
        private int _wildMemoryCount;
        private bool _wildKnown;
        private bool _needsPeople;
        private bool _convertWanted;
        private int _peakPeople;
        private bool[] _knownSite = Array.Empty<bool>();
        private long[] _siteRetryTick = Array.Empty<long>();
        private readonly WorldCoord[] _enemyBases = new WorldCoord[TribeId.MaxTribes];
        private readonly EntityId[] _worshippers = new EntityId[OrderLimits.MaxListedUnits];
        private int _convertSpell = -2;
        private long _nextConvertTurn;

        // A site is known once the tribe has seen it (a human sees it on the map the same way).
        private void DiscoverSites(in AiContext context)
        {
            ISiteBindingsView sites = context.View.SiteBindings;
            if (_knownSite.Length < sites.Count)
            {
                Array.Resize(ref _knownSite, sites.Count);
                Array.Resize(ref _siteRetryTick, sites.Count);
            }

            MapMetrics metrics = context.View.Map.Metrics;
            for (int trigger = 0; trigger < sites.Count; trigger++)
            {
                if (!_knownSite[trigger] && TaskUnits.TryPosition(context.View, sites.SiteOf(trigger), out WorldCoord at)
                    && context.Knowledge.Sees(metrics.CellOf(at)))
                {
                    _knownSite[trigger] = true;
                }
            }
        }

        // Worship: the best known open site (expected reward / (distance + 8)) within worshipRisk + RewardRisk (a big reward
        // is worth more danger), with idle braves (or the shaman at shaman-only sites). One site at a time.
        private void PlanWorship(in AiContext context, BaseLayout layout)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            if (context.Parameters.Get(ids.Worship) == 0)
            {
                return;
            }

            if (HasLive(context, AiTaskKind.Worship))
            {
                TopUpWorship(context);
                return;
            }

            long unknown = UnknownReward(context);

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int risk = context.Parameters.Get(ids.WorshipRisk);
            bool shamanFree = !_shaman.IsNone && (context.Claims.IsFree(_shaman) || ShamanModule.IsWalkingHome(context, _shaman, out _));
            int baseLand = HomeLand.Mass(context, layout);
            bool takeBest = context.Rng.Chance(context.Parameters.Get(ids.EconomyPlanning));
            int chosen = -1;
            int candidates = 0;
            long bestScore = long.MinValue;
            int chosenNeed = 0;
            bool chosenShaman = false;
            bool chosenRisky = false;
            for (int trigger = 0; trigger < _knownSite.Length; trigger++)
            {
                EntityId site = view.SiteBindings.SiteOf(trigger);
                if (!_knownSite[trigger] || !WorshipSites.TryReadout(view, site, context.Tribe, out SiteReadout readout) || readout.Resting
                    || !TaskUnits.TryPosition(view, site, out WorldCoord at))
                {
                    continue;
                }

                // Walkable only (review: a site on another landmass failed at once and was retried every think); a failed trip
                // waits WorshipRetryTicks.
                int siteLand = context.Map.LandmassOf(view, at);
                int ownLand = readout.ShamansOnly ? ShamanLand(context) : baseLand;
                if (context.Tick < _siteRetryTick[trigger] || (siteLand >= 0 && ownLand >= 0 && siteLand != ownLand))
                {
                    continue;
                }

                long expected = SiteReward(context, trigger, site, unknown);
                if (expected <= 0)
                {
                    continue;
                }

                int need = readout.ShamansOnly ? 1 : Math.Max(1, readout.Slots - readout.Filled);
                long stake = readout.ShamansOnly ? _shamanValue : (long)need * _braveValue;
                int danger = DangerPercent(context, at);
                if (danger > risk + RewardRisk(expected, stake))
                {
                    continue;
                }

                if (readout.ShamansOnly ? !shamanFree : _braveCount == 0)
                {
                    continue;
                }

                long score = expected * 16 / ((metrics.DistanceUnits(layout.Centre, at) / MapMetrics.UnitsPerCell) + 8);
                candidates++;
                bool take = takeBest ? score > bestScore : context.Rng.NextInt(candidates) == 0;
                if (take)
                {
                    bestScore = score;
                    chosen = trigger;
                    chosenNeed = need;
                    chosenShaman = readout.ShamansOnly;
                    chosenRisky = danger > risk;
                }
            }

            if (chosen < 0 || !context.Ai.TryCreateTask(AiTaskKind.Worship, AiPriorityClass.Opportunistic, AiTaskOriginKind.Module, Id.Value,
                    out AiTaskId task))
            {
                return;
            }

            ref AiTask worship = ref context.Tasks.Get(task);
            worship.TargetEntity = view.SiteBindings.SiteOf(chosen);
            worship.TargetPoint = layout.Centre;
            worship.SiteIndex = chosen;
            if (chosenRisky)
            {
                Escort(context, worship.TargetEntity, layout.Centre);
            }

            if (chosenShaman)
            {
                context.Ai.TakeUnit(_shaman, task); // from her walk home (IsWalkingHome) or free
                return;
            }

            int sent = Math.Min(chosenNeed, _braveCount);
            _braveCount -= sent;
            Claim(context, task, _braves, _braveCount, sent);
        }

        /// <summary>Mana equivalent of one point of <c>victorySite</c> for a site that wins the match.</summary>
        public const long VictoryValuePerPoint = 10_000;

        /// <summary>Most idle soldiers that guard a worship site over <c>worshipRisk</c> (worship with an escort).</summary>
        public const int MaxEscort = 4;

        /// <summary>How far from the site, towards home, the escort stands (the site's own cell refuses a guard order).</summary>
        public const int EscortCells = 3;

        /// <summary>Relevance of a worship escort's post (below a wave's <see cref="MilitaryModule.WaveTakesBelowRelevance"/>).</summary>
        public const int EscortRelevance = 20;

        // Soldiers guard the site while the worship lasts, EscortCells from it on the way home: a temporary defence post that
        // Defence staffs, outside the posts' budget, and the worship's end removes. As many as the idle soldiers and soldiers
        // resting in huts, at most MaxEscort.
        private void Escort(in AiContext context, EntityId site, WorldCoord home)
        {
            if (_soldierCount + _hutSoldierCount == 0 || _escortPost != 0 || !(_ai.Ports.Posts is IPostRegistry posts)
                || !TaskUnits.TryPosition(context.View, site, out WorldCoord at))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            CellCoord cell = metrics.CellOf(ShamanModule.Behind(metrics, at, home, EscortCells * MapMetrics.UnitsPerCell));
            var post = new DefencePost
            {
                Kind = DefencePostKind.Guard,
                Cell = cell,
                To = cell,
                Wanted = (byte)Math.Min(MaxEscort, _soldierCount + _hutSoldierCount),
                Relevance = EscortRelevance,
                Mode = DefencePostMode.Once,
                Origin = DefencePostOrigin.Escort,
            };
            _escortPost = posts.AddPost(context, in post);
        }

        // The live worship trip at a site for several people keeps its seats filled with idle braves (Krampus's level 7: a head
        // contested by two tribes never filled its 5 seats with the 1–2 braves idle when the trip started).
        private void TopUpWorship(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity && _braveCount + _hutBraveCount > 0; slot++)
            {
                if (!tasks.IsUsed(slot) || tasks.At(slot).Kind != AiTaskKind.Worship || tasks.At(slot).Status != AiTaskStatus.Running)
                {
                    continue;
                }

                ref AiTask worship = ref tasks.At(slot);
                if (!WorshipSites.TryReadout(context.View, worship.TargetEntity, context.Tribe, out SiteReadout readout) || readout.ShamansOnly)
                {
                    return;
                }

                int missing = Math.Max(0, readout.Slots - TaskUnits.Collect(context, worship, _worshippers));
                int sent = Math.Min(missing, _braveCount);
                if (sent > 0)
                {
                    _braveCount -= sent;
                    Claim(context, worship.Id, _braves, _braveCount, sent);
                    Array.Copy(_braves, _braveCount, _worshippers, 0, sent);
                    context.Orders.Send(WorshipCommand.ForUnits(worship.TargetEntity, _worshippers, sent), worship.Id);
                    worship.Timer = context.Tick;
                }

                // Then braves resting in huts: out of the hut, then the worship order queued behind it.
                int housed = Math.Min(missing - sent, _hutBraveCount);
                if (housed > 0)
                {
                    _hutBraveCount -= housed;
                    Claim(context, worship.Id, _hutBraves, _hutBraveCount, housed);
                    Array.Copy(_hutBraves, _hutBraveCount, _worshippers, 0, housed);
                    context.Orders.Send(LeaveBuildingCommand.ForUnits(_worshippers, housed), worship.Id);
                    context.Orders.Send(WorshipCommand.ForUnits(worship.TargetEntity, _worshippers, housed, OrderFlags.Queue), worship.Id);
                    worship.Timer = context.Tick;
                }

                return;
            }
        }

        /// <summary>How long a site waits after a failed worship trip before it is tried again (30 s).</summary>
        public const int WorshipRetryTicks = 48 * 30;

        // A failed worship trip (people lost or the site out of reach) keeps its site off the list for WorshipRetryTicks.
        private void WorshipEnded(in AiTask task, in AiContext context)
        {
            if (task.Status == AiTaskStatus.Failed && task.SiteIndex >= 0 && task.SiteIndex < _siteRetryTick.Length)
            {
                _siteRetryTick[task.SiteIndex] = context.Tick + context.Clock.Ticks(WorshipRetryTicks);
            }
        }

        /// <summary>Most extra danger (percent) a big reward makes worth it, on top of <c>worshipRisk</c>.</summary>
        public const int MaxRewardRisk = 40;

        // Extra danger accepted for a reward (sites between tribes were never worth worshipping): up to MaxRewardRisk as the
        // expected reward outgrows what the worshippers are worth (reward = stake: half of it).
        internal static int RewardRisk(long expected, long stake)
        {
            if (expected <= 0)
            {
                return 0;
            }

            return (int)(MaxRewardRisk * expected / (expected + Math.Max(1, stake)));
        }

        // Conversion: the shaman casts convert at the biggest group of wildmen the tribe sees or remembers within
        // convertRadius (convertNeedRadius while it needs people) (wildmen in the group x 1000 / (distance + 4)) within
        // worshipRisk, when it has a charge and is free. While it needs people and knows wildmen it asks Spells for a charge.
        private void PlanConversion(in AiContext context, BaseLayout layout)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int people = context.Knowledge.Own.People;
            _peakPeople = Math.Max(_peakPeople, people);
            int spell = ConvertSpell(context);
            // The tribe's need alone, whatever it converts with (convert-race turns convertWild on from it).
            _needsPeople = IsEarly(context) || AfterLosses(context, people); // not for room in the huts alone
            if (context.Parameters.Get(ids.ConvertWild) == 0 || _shaman.IsNone || spell < 0 || IsFull(context, people))
            {
                _wildKnown = false; // nothing to convert with, or no room: the idle charge plan leaves convert alone
                if (spell >= 0)
                {
                    AskCharge(context, spell, false);
                }

                return;
            }

            bool need = PeopleWanted(context, people);
            int radius = context.Parameters.Get(ids.ConvertRadius);
            if (need)
            {
                radius = Math.Max(radius, context.Parameters.Get(ids.ConvertNeedRadius));
            }

            RememberWild(context, layout);
            int count = CollectWild(context, layout, radius);
            AskCharge(context, spell, need && count > 0 && _ai.Threats.WorstSeverity == 0);
            bool shamanFree = context.Claims.IsFree(_shaman) || ShamanModule.IsWalkingHome(context, _shaman, out _);
            if (count == 0 || !shamanFree || context.Turn < _nextConvertTurn || HasLive(context, AiTaskKind.ConvertWild))
            {
                return;
            }

            ref readonly TribeSpellState state = ref context.View.Spells.State(context.Tribe, spell);
            if (state.Charges + state.BonusCharges <= 0)
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            int risk = context.Parameters.Get(ids.WorshipRisk);
            bool takeBest = context.Rng.Chance(context.Parameters.Get(ids.EconomyPlanning));
            int chosen = -1;
            int candidates = 0;
            long bestScore = long.MinValue;
            int enemies = KnownEnemyBases(context);
            for (int i = 0; i < count; i++)
            {
                if (DangerPercent(context, _wild[i]) > risk || OnEnemyGround(metrics, layout.Centre, _wild[i], enemies))
                {
                    continue;
                }

                int group = 0;
                for (int j = 0; j < count; j++)
                {
                    if (metrics.IsWithinUnits(_wild[i], _wild[j], WildGroupCells * MapMetrics.UnitsPerCell))
                    {
                        group += _wildWeight[j];
                    }
                }

                long score = group * 1000L / ((metrics.DistanceUnits(layout.Centre, _wild[i]) / MapMetrics.UnitsPerCell) + 4);
                candidates++;
                bool take = takeBest ? score > bestScore : context.Rng.NextInt(candidates) == 0;
                if (take)
                {
                    bestScore = score;
                    chosen = i;
                }
            }

            if (chosen < 0 || !context.Ai.TryCreateTask(AiTaskKind.ConvertWild, AiPriorityClass.Opportunistic, AiTaskOriginKind.Module, Id.Value,
                    out AiTaskId task))
            {
                return;
            }

            ref AiTask convert = ref context.Tasks.Get(task);
            convert.TargetEntity = _shaman;
            convert.TargetPoint = _wild[chosen];
            convert.DefinitionId = spell;
            convert.CastMode = CastTaskHandler.Reaim; // they wander while she walks: aim when she gets there
            context.Ai.TakeUnit(_shaman, task); // free or from her walk home (bible O2: she converts, she does not commute)
        }

        /// <summary>Cells round a cast's first point where the targets are looked for again when the shaman gets there.</summary>
        public const int AimCells = 12;

        /// <inheritdoc />
        /// <remarks>Convert: the wildman in range (seen now, within <see cref="AimCells"/> of the first point) with the most
        /// wildmen within WildGroupCells of him; ties go to the nearer.</remarks>
        public bool TryAim(in AiTask task, in AiContext context, WorldCoord shaman, int range, out WorldCoord point)
        {
            IWorldView view = context.View;
            EntityPoolView<UnitData> units = view.Entities.Units;
            MapMetrics metrics = view.Map.Metrics;
            int count = 0;
            for (int slot = 0; slot < units.HighWater && count < _wild.Length; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                WorldCoord at = unit.Transform.Position;
                if (IsWild(view, in unit) && metrics.IsWithinUnits(at, shaman, range) && metrics.IsWithinUnits(at, task.TargetPoint, AimCells * MapMetrics.UnitsPerCell)
                    && context.Knowledge.Sees(metrics.CellOf(at)))
                {
                    _wild[count++] = at;
                }
            }

            point = task.TargetPoint;
            int best = -1;
            int bestGroup = 0;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                int group = 0;
                for (int j = 0; j < count; j++)
                {
                    if (metrics.IsWithinUnits(_wild[i], _wild[j], WildGroupCells * MapMetrics.UnitsPerCell))
                    {
                        group++;
                    }
                }

                int distance = metrics.DistanceUnits(_wild[i], shaman);
                if (group > bestGroup || (group == bestGroup && distance < bestDistance))
                {
                    best = i;
                    bestGroup = group;
                    bestDistance = distance;
                }
            }

            if (best < 0)
            {
                return false;
            }

            point = _wild[best];
            return true;
        }

        /// <summary>True while the tribe knows wildmen it could convert (seen now or remembered); Spells charges convert only then.</summary>
        public bool KnowsWild => _wildKnown;

        /// <inheritdoc />
        public bool NeedsPeople => _needsPeople;

        /// <summary>
        /// True while the tribe needs people: early game (<c>convertEarly</c>), at least <c>hutMargin</c> free housing under its
        /// people cap (huts outgrow the people), or people below <c>convertLossPercent</c> of their peak.
        /// </summary>
        private bool PeopleWanted(in AiContext context, int people)
        {
            return IsEarly(context)
                || context.View.Tribes.PeopleCap(context.Tribe) - people >= Math.Max(1, context.Parameters.Get(_ai.OperationsParameters.HutMargin))
                || AfterLosses(context, people);
        }

        // At the match's limit a convert cast takes nobody: no trip, no charge.
        private static bool IsFull(in AiContext context, int people)
        {
            int limit = context.View.Tribes[context.Tribe].MaxPopulation;
            return limit > 0 && people >= limit;
        }

        private bool IsEarly(in AiContext context) => context.Tick < context.Parameters.Get(_ai.OperationsParameters.ConvertEarly);

        private bool AfterLosses(in AiContext context, int people) =>
            (long)people * 100 < (long)_peakPeople * context.Parameters.Get(_ai.OperationsParameters.ConvertLossPercent);

        // While needed (and no threat), one convert charge is asked of Spells with a rolling deadline ConvertWantTicks ahead,
        // renewed every think: ahead of the open-ended needs (the defence reserve while nothing is in the base) and the idle
        // damage spells, behind wave and terrain needs due sooner. Dropped once not needed or a threat shows (only early, after
        // losses or with room, and calm).
        private void AskCharge(in AiContext context, int spell, bool want)
        {
            if ((!want && !_convertWanted) || !(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            int charges = 0;
            if (want)
            {
                charges = 1;
            }

            if (spells.Want(spell, charges, context.Tick + context.Clock.Ticks(ConvertWantTicks), ConvertWantValue, Id))
            {
                _convertWanted = want;
            }
        }

        // Wildmen seen now go into the memory (one entry per group, WildGroupCells apart); an entry whose spot is seen with
        // no wildmen there, or older than WildMemoryTicks, is dropped.
        private void RememberWild(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            for (int m = _wildMemoryCount - 1; m >= 0; m--)
            {
                if (context.Tick - _wildMemoryTick[m] > context.Clock.Ticks(WildMemoryTicks) || context.Knowledge.Sees(metrics.CellOf(_wildMemory[m])))
                {
                    _wildMemoryCount--;
                    _wildMemory[m] = _wildMemory[_wildMemoryCount];
                    _wildMemoryTick[m] = _wildMemoryTick[_wildMemoryCount];
                    _wildMemoryWeight[m] = _wildMemoryWeight[_wildMemoryCount];
                }
            }

            int land = ShamanLand(context);
            int far = context.Parameters.Get(_ai.OperationsParameters.ConvertNeedRadius);
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot) || !IsWild(view, in units.Read(slot)))
                {
                    continue;
                }

                WorldCoord at = units.Read(slot).Transform.Position;
                if (!context.Knowledge.Sees(metrics.CellOf(at)) || !layout.IsWithin(metrics, at, far) || (land >= 0 && context.Map.LandmassOf(view, at) != land))
                {
                    continue;
                }

                Remember(context, metrics, at);
            }
        }

        private void Remember(in AiContext context, MapMetrics metrics, WorldCoord at)
        {
            for (int m = 0; m < _wildMemoryCount; m++)
            {
                if (_wildMemoryTick[m] == context.Tick && metrics.IsWithinUnits(_wildMemory[m], at, WildGroupCells * MapMetrics.UnitsPerCell))
                {
                    _wildMemoryWeight[m]++;
                    return;
                }
            }

            int index = _wildMemoryCount;
            if (index == MaxWildMemory)
            {
                index = 0; // full: the oldest entry makes room
                for (int m = 1; m < _wildMemoryCount; m++)
                {
                    if (_wildMemoryTick[m] < _wildMemoryTick[index])
                    {
                        index = m;
                    }
                }
            }
            else
            {
                _wildMemoryCount++;
            }

            _wildMemory[index] = at;
            _wildMemoryTick[index] = context.Tick;
            _wildMemoryWeight[index] = 1;
        }

        // Wildmen the tribe sees within radius cells of the base centre, on the shaman's land mass (once the map is analysed),
        // then the remembered groups out of sight within radius (weighted by their size).
        // The known enemy bases (base centre, else the shaman when she is outside our defence radius) into _enemyBases; returns how many.
        private int KnownEnemyBases(in AiContext context)
        {
            IWorldView view = context.View;
            int count = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes && count < _enemyBases.Length; raw++)
            {
                TribeId tribe = TribeId.FromRaw((byte)raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                Knowledge.EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, view.Map.Metrics);
                if (estimate.HasBase)
                {
                    _enemyBases[count++] = estimate.BaseCentre;
                }
                else if (!estimate.Shaman.IsNone && !_ai.Base.IsWithin(view.Map.Metrics, estimate.ShamanPosition, _ai.Base.DefenceRadius))
                {
                    _enemyBases[count++] = estimate.ShamanPosition;
                }
            }

            return count;
        }

        // The shaman went into enemy land to convert. A wildman counts as enemy ground when a known enemy base is nearer to it
        // than our own base is.
        private bool OnEnemyGround(MapMetrics metrics, WorldCoord home, WorldCoord at, int enemies)
        {
            int ours = metrics.DistanceUnits(home, at);
            for (int e = 0; e < enemies; e++)
            {
                if (metrics.DistanceUnits(_enemyBases[e], at) <= ours)
                {
                    return true;
                }
            }

            return false;
        }

        private int CollectWild(in AiContext context, BaseLayout layout, int radius)
        {
            IWorldView view = context.View;
            EntityPoolView<UnitData> units = view.Entities.Units;
            MapMetrics metrics = view.Map.Metrics;
            int land = ShamanLand(context);
            int count = 0;
            for (int slot = 0; slot < units.HighWater && count < _wild.Length; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                WorldCoord at = unit.Transform.Position;
                if (IsWild(view, in unit) && layout.IsWithin(metrics, at, radius) && context.Knowledge.Sees(metrics.CellOf(at))
                    && (land < 0 || context.Map.LandmassOf(view, at) == land))
                {
                    _wildWeight[count] = 1;
                    _wild[count++] = at;
                }
            }

            for (int m = 0; m < _wildMemoryCount && count < _wild.Length; m++)
            {
                if (_wildMemoryTick[m] != context.Tick && layout.IsWithin(metrics, _wildMemory[m], radius))
                {
                    _wildWeight[count] = _wildMemoryWeight[m];
                    _wild[count++] = _wildMemory[m];
                }
            }

            _wildKnown = count > 0;
            return count;
        }

        private int ShamanLand(in AiContext context)
        {
            if (TaskUnits.TryPosition(context.View, _shaman, out WorldCoord shaman))
            {
                return context.Map.LandmassOf(context.View, shaman);
            }

            return -1;
        }

        private static bool IsWild(IWorldView view, in UnitData unit) =>
            unit.Owner.IsNeutral && unit.Health > 0 && view.Definitions.Unit(unit.Definition).Role == UnitRole.Wild;

        // The convert spell: the first enabled spell whose AI role is Economy with the Conversion role (resolved once).
        private int ConvertSpell(in AiContext context)
        {
            if (_convertSpell != -2)
            {
                return _convertSpell;
            }

            AiContentIndex content = _ai.Shared.Content;
            _convertSpell = -1;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                if (content.IsSpellEnabled(spell) && traits.SpellRole == AiSpellRole.Economy && (traits.Roles & AiRoles.Conversion) != 0)
                {
                    _convertSpell = spell;
                    break;
                }
            }

            return _convertSpell;
        }

        // What a site is worth (as a human sees it): a vault shows its reward to everyone, so it is worth that reward; any
        // other site gives one of the rewards not on a vault, unknown which (the question marks of the spell and building
        // panels): the mean of those.
        private long SiteReward(in AiContext context, int trigger, EntityId site, long unknown)
        {
            if (WorshipSites.WinsMatch(context.View, trigger))
            {
                // The victory gargoyle (plan F19.6 §9.4): worth the match, victorySite × VictoryValuePerPoint (0 = ignored).
                return (long)context.Parameters.Get(_ai.OperationsParameters.VictorySite) * VictoryValuePerPoint;
            }

            if (!WorshipSites.IsVault(context.View, site))
            {
                return unknown;
            }

            RewardPool pool = context.Capabilities.Rewards;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool.At(i).Trigger == trigger)
                {
                    return RewardValue(context, in pool.At(i));
                }
            }

            return 0;
        }

        // The mean value, for this tribe, of the rewards the level still offers away from vaults (0 when none; with
        // worshipOnlyNew only those it lacks count).
        private long UnknownReward(in AiContext context)
        {
            RewardPool pool = context.Capabilities.Rewards;
            ISiteBindingsView sites = context.View.SiteBindings;
            bool onlyNew = context.Parameters.Get(_ai.OperationsParameters.WorshipOnlyNew) != 0;
            long sum = 0;
            int count = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                ref readonly RewardPool.Entry entry = ref pool.At(i);
                if (WorshipSites.IsVault(context.View, sites.SiteOf(entry.Trigger)))
                {
                    continue;
                }

                long value = RewardValue(context, in entry);
                if (value <= 0 && onlyNew)
                {
                    continue; // worshipOnlyNew: the mean of what the tribe lacks, not diluted by what it has
                }

                sum += value;
                count++;
            }

            return count == 0 ? 0 : sum / count;
        }

        // One reward for this tribe, in mana equivalent (a spell or building it cannot get yet is worth capabilityValue more;
        // charges and uses count: rewards the tribe lacks are worth getting even if not for good).
        private long RewardValue(in AiContext context, in RewardPool.Entry entry)
        {
            int capability = context.Parameters.Get(_ai.KnowledgeParameters.CapabilityValue);
            int count = Math.Max(1, entry.Count);
            long value;
            if (context.Parameters.Get(_ai.OperationsParameters.WorshipOnlyNew) != 0)
            {
                // AI cycle 5: worship ties braves up for minutes; only a spell or building the tribe lacks pays.
                bool lacks = (entry.Kind == RewardLookKind.Spell && context.Capabilities.Spell(entry.Definition) == Obtainability.Cannot)
                    || (entry.Kind == RewardLookKind.Building && context.Capabilities.Building(entry.Definition) == Obtainability.Cannot);
                if (!lacks)
                {
                    return 0;
                }
            }

            switch (entry.Kind)
            {
                case RewardLookKind.Spell:
                    value = (long)context.Valuation.SpellValue(entry.Definition) * count;
                    if (context.Capabilities.Spell(entry.Definition) == Obtainability.Cannot)
                    {
                        value += capability;
                    }

                    return value;
                case RewardLookKind.Building:
                    value = (long)context.Valuation.BuildingValue(entry.Definition) * count;
                    if (context.Capabilities.Building(entry.Definition) == Obtainability.Cannot)
                    {
                        value += capability;
                    }

                    return value;
                case RewardLookKind.Mana:
                    return count; // values are in mana equivalent, so an amount of mana is its own value
                default:
                    return context.Parameters.Get(_ai.KnowledgeParameters.ValueBrave);
            }
        }
    }
}
