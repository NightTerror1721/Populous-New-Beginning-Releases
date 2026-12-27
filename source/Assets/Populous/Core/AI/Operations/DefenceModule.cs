using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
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
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Defence manager, threat answers (plan F15.7a, design module <c>defence</c>): every 2 turns while there are threats
    /// (else 16) it answers each threat inside the defence radius plus <c>pursueCells</c>, most urgent first, up to
    /// <c>maxDefences</c> at once: an Emergency Defend task with the nearest free soldiers until their strength (Valuation,
    /// dps x health) reaches the threat's times <c>safetyFactor</c> (own preachers first, up to <c>preachersDefend</c>,
    /// against preachers converting). Live answers are reinforced while short. At <c>callToArmsAt</c> severity it sounds the
    /// call to arms (at most every <see cref="CallToArmsEveryTicks"/>). Soldiers housed in huts or garrisoning towers stay
    /// where they are (they defend from there); a task holds at most <see cref="OrderLimits.MaxListedUnits"/> defenders.
    /// It also keeps the defence plan (posts, patrols, tower garrisons and tower sites: <c>DefenceModule.Posts.cs</c>).
    /// </summary>
    public sealed partial class DefenceModule : IAiModule, IPostRegistry
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new DefenceFactory();

        /// <summary>Least time between two calls to arms (30 s).</summary>
        public const int CallToArmsEveryTicks = 1440;

        /// <summary>A Defend task follows a threat of its kind and source whose centre moved less than this.</summary>
        public const int SameThreatCells = 24;

        /// <summary>Threat severity that springs a hut ambush (an attack: band Local).</summary>
        public const int AmbushSeverity = 20;

        /// <summary>Least time between two ambush scans (10 s).</summary>
        public const int AmbushEveryTicks = 480;

        private const int MinDefenders = 2;

        /// <summary><see cref="AiTask.Phase"/> of a Defend task whose soldiers wait at the edge for a warned group (P3).</summary>
        internal const byte WarnPhase = 1;

        /// <summary>With no free soldier left, at most this many braves answer a threat inside the defence radius (remnants
        /// inside the base are finished off).</summary>
        public const int MaxBraveDefenders = 6;

        private readonly TribeAi _ai;
        private readonly EntityId[] _picked = new EntityId[16];
        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private long _lastCall = long.MinValue / 2;
        private readonly EntityId[] _ambush = new EntityId[OrderLimits.MaxListedUnits];
        private long _lastAmbush = long.MinValue / 2;

        private DefenceModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Defence;

        /// <inheritdoc />
        public int PeriodTurns => _ai.Threats.Count > 0 ? 2 : 16;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!layout.HasCentre)
            {
                return;
            }

            ThreatList threats = _ai.Threats;
            AiOperationsParameters ids = _ai.OperationsParameters;
            int live = Reinforce(context, layout, out int warnings);
            SpringAmbush(context, layout, threats);
            for (int pass = 0; pass < threats.Count && live < context.Parameters.Get(ids.MaxDefences); pass++)
            {
                int index = NextByUrgency(context, threats, layout);
                if (index < 0)
                {
                    break;
                }

                ref readonly Threat threat = ref threats.At(index);
                int count = Pick(context, layout, in threat, 0, out _);
                if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Defend, AiPriorityClass.Emergency, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    break;
                }

                ref AiTask created = ref context.Tasks.Get(task);
                created.TargetPoint = threat.Centre;
                created.ThreatKind = threat.Kind;
                created.ThreatSource = threat.Source.Raw;
                Claim(context, task, count);
                live++;
                CallToArms(context, in threat);
            }

            Warn(context, layout, warnings);
            KeepPlan(context, layout);
            KeepPosts(context, layout);
            StaffPosts(context, layout);
            KeepReserve(context, layout);
        }

        // P3: an enemy group in the warning ring (past the territory, not in yet) is met by soldiers waiting at the own
        // building nearest to it, up to maxWarnings groups on top of maxDefences; the task turns into an ordinary defence once
        // the group comes in (DefendTaskHandler).
        private void Warn(in AiContext context, BaseLayout layout, int warnings)
        {
            ThreatList threats = _ai.Threats;
            int most = context.Parameters.Get(_ai.OperationsParameters.MaxWarnings);
            for (int pass = 0; pass < threats.Count && warnings < most; pass++)
            {
                int index = NextWarning(context, threats);
                if (index < 0)
                {
                    return;
                }

                ref readonly Threat threat = ref threats.At(index);
                if (!TryNearestBuilding(context, threat.Centre, out WorldCoord hold))
                {
                    return;
                }

                int count = Pick(context, layout, in threat, 0, out _, default, hold);
                if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Defend, AiPriorityClass.Emergency, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    return;
                }

                ref AiTask created = ref context.Tasks.Get(task);
                created.TargetPoint = threat.Centre;
                created.TargetCell = context.View.Map.Metrics.CellOf(hold);
                created.Phase = WarnPhase;
                created.ThreatKind = threat.Kind;
                created.ThreatSource = threat.Source.Raw;
                Claim(context, task, count);
                warnings++;
            }
        }

        // The most urgent noticed group of enemy people in the warning ring, off the territory, that no Defend task answers, or -1.
        private int NextWarning(in AiContext context, ThreatList threats)
        {
            int best = -1;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                if (!Answers(threat.Kind) || !threat.Noticed || threat.InTerritory || !threat.Warned || threat.Attackers.Count == 0
                    || Answered(context, i) || (best >= 0 && threats.At(best).Urgency >= threat.Urgency))
                {
                    continue;
                }

                best = i;
            }

            return best;
        }

        // The own building (not a plan) nearest to `at`.
        private static bool TryNearestBuilding(in AiContext context, WorldCoord at, out WorldCoord nearest)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            MapMetrics metrics = context.View.Map.Metrics;
            long best = long.MaxValue;
            nearest = default;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner != context.Tribe || building.Phase == BuildingPhase.None || building.Phase == BuildingPhase.Plan)
                {
                    continue;
                }

                long distance = metrics.DistanceSquaredRaw(building.Transform.Position, at);
                if (distance < best)
                {
                    best = distance;
                    nearest = building.Transform.Position;
                }
            }

            return best != long.MaxValue;
        }

        // housedSoldiers Ambush (hut-ambush tactic): when an attack (severity from AmbushSeverity) is inside the defence radius,
        // every soldier hidden in a hut there comes out at once (one Emergency Unhouse task); outside, they are free defenders.
        private void SpringAmbush(in AiContext context, BaseLayout layout, ThreatList threats)
        {
            if ((HousedSoldiers)context.Parameters.Get(_ai.OperationsParameters.HousedSoldiers) != HousedSoldiers.Ambush
                || context.Tick - _lastAmbush < context.Clock.Ticks(AmbushEveryTicks))
            {
                return;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            bool attacked = false;
            for (int i = 0; i < threats.Count && !attacked; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                attacked = threat.Severity >= AmbushSeverity && layout.IsWithin(metrics, threat.Centre, layout.DefenceRadius);
            }

            if (!attacked)
            {
                return;
            }

            OwnUnits own = context.Units;
            int count = 0;
            for (int i = 0; i < own.Count && count < _ambush.Length; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (unit.Place == OwnUnitPlace.Resting && UnitRoles.Has(UnitRoleMask.Fighters, unit.Role) && context.Claims.IsFree(unit.Id)
                    && layout.IsWithin(metrics, unit.Position, layout.DefenceRadius))
                {
                    _ambush[count++] = unit.Id;
                }
            }

            _lastAmbush = context.Tick; // one scan per AmbushEveryTicks while attacked
            if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.Unhouse, AiPriorityClass.Emergency, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                context.Claims.TryClaim(_ambush[i], ClaimOwner.ForTask(task));
            }
        }

        // At callToArmsAt severity the drum towers arm the braves (at most every CallToArmsEveryTicks).
        private void CallToArms(in AiContext context, in Threat threat)
        {
            if (threat.Severity >= context.Parameters.Get(_ai.OperationsParameters.CallToArmsAt) && context.Tick - _lastCall >= context.Clock.Ticks(CallToArmsEveryTicks))
            {
                context.Orders.Send(new CallToArmsCommand(), AiTaskId.None);
                _lastCall = context.Tick;
            }
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context) => PostTaskEnded(in task, context);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_lastCall);
            hasher.Add(_plannedTowers);
            hasher.Add(_lastAmbush);
        }

        /// <summary>The threat <paramref name="task"/> answers (same kind and source, centre within <see cref="SameThreatCells"/>; a
        /// <see cref="WarnPhase"/> task any kind of its source with attackers), or -1.</summary>
        internal static int ThreatOf(in AiContext context, in AiTask task)
        {
            ThreatList threats = context.Ai.Threats;
            MapMetrics metrics = context.View.Map.Metrics;
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                // A group met at the edge keeps its task whatever its kind turns into as it comes in (a Raid becomes a BaseAttack).
                bool kindFits = threat.Kind == task.ThreatKind || (task.Phase == WarnPhase && threat.Attackers.Count > 0);
                if (!kindFits || threat.Source.Raw != task.ThreatSource)
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(threat.Centre, task.TargetPoint);
                if (distance < bestDistance && distance <= SameThreatCells * MapMetrics.UnitsPerCell)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Whether Defence answers threats of <paramref name="kind"/>.</summary>
        /// <summary>
        /// How far from the base centre a threat of <paramref name="kind"/> is answered: the defence radius plus pursueCells,
        /// and preacherReachCells more for a preacher converting the tribe's people (they are lost wherever they listen).
        /// </summary>
        internal static int ReachFor(in AiContext context, BaseLayout layout, ThreatKind kind)
        {
            AiOperationsParameters ids = context.Ai.OperationsParameters;
            int reach = layout.DefenceRadius + context.Parameters.Get(ids.PursueCells);
            if (kind == ThreatKind.PreacherConverting)
            {
                reach += context.Parameters.Get(ids.PreacherReachCells);
            }

            return reach;
        }

        internal static bool Answers(ThreatKind kind) =>
            kind == ThreatKind.BaseAttack || kind == ThreatKind.Raid || kind == ThreatKind.Siege || kind == ThreatKind.SpyInBase
            || kind == ThreatKind.PreacherConverting || kind == ThreatKind.ShamanInDanger || kind == ThreatKind.BridgeLanding
            || kind == ThreatKind.Intrusion;

        /// <summary>
        /// Whether a Defend task still answers <paramref name="threat"/>: on the territory, within pursueCells of it, or (as
        /// before) within the defence radius plus pursueCells (and the preacher reach) of the base centre.
        /// </summary>
        internal static bool InReach(in AiContext context, BaseLayout layout, in Threat threat)
        {
            if (threat.InTerritory || layout.IsWithin(context.View.Map.Metrics, threat.Centre, ReachFor(context, layout, threat.Kind)))
            {
                return true;
            }

            TribeAi ai = context.Ai;
            int edge = context.Parameters.Get(ai.KnowledgeParameters.TerritoryCells) + context.Parameters.Get(ai.OperationsParameters.PursueCells);
            return ai.Territory.IsWithin(context.View, threat.Centre, edge);
        }

        // Where defenders for a threat at `at` come from: the base circle when it lies in it (as before), else the same reach
        // round the threat itself (an outlying building of the territory).
        private WorldCoord DefenderArea(in AiContext context, BaseLayout layout, WorldCoord at) =>
            layout.IsWithin(context.View.Map.Metrics, at, layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells))
                ? layout.Centre : at;

        // Live Defend tasks: each short of strength gets more defenders. Returns how many answer threats (warnings: how many
        // wait at the edge, AiTask.Phase WarnPhase, not counted in maxDefences).
        private int Reinforce(in AiContext context, BaseLayout layout, out int warnings)
        {
            AiTaskStore tasks = context.Tasks;
            int live = 0;
            warnings = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!tasks.IsUsed(slot) || tasks.At(slot).Kind != AiTaskKind.Defend || tasks.At(slot).OriginId != Id.Value)
                {
                    continue;
                }

                int index = ThreatOf(context, tasks.At(slot));
                if (index < 0)
                {
                    continue; // its threat is gone: the handler ends it this turn, so it does not block a new answer
                }

                ref readonly Threat threat = ref _ai.Threats.At(index);
                bool waiting = tasks.At(slot).Phase == WarnPhase;
                if (waiting)
                {
                    warnings++;
                }
                else
                {
                    live++;
                    CallToArms(context, in threat);
                }

                tasks.At(slot).TargetPoint = threat.Centre;
                GroupPower have = Strength(context, tasks.At(slot));
                WorldCoord? meet = waiting ? context.View.Map.Metrics.CellCenter(tasks.At(slot).TargetCell) : (WorldCoord?)null;
                int count = Pick(context, layout, in threat, have.Count, out _, have, meet);
                Claim(context, tasks.At(slot).Id, count);
            }

            return live;
        }

        private GroupPower Strength(in AiContext context, in AiTask task)
        {
            int count = TaskUnits.Collect(context, task, _units);
            var power = default(GroupPower);
            for (int i = 0; i < count; i++)
            {
                if (context.View.Entities.Units.TryRead(_units[i], out int slot))
                {
                    power.Add(in _ai.Valuation.Power(context.View.Entities.Units.Read(slot).Definition.Value));
                }
            }

            return power;
        }

        // The most urgent answerable threat inside reach, noticed (reactionDelay passed), that no Defend task answers yet, or -1.
        private int NextByUrgency(in AiContext context, ThreatList threats, BaseLayout layout)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int best = -1;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                bool answers = Answers(threat.Kind)
                    || (threat.Kind == ThreatKind.EnemyShamanNear && (threat.InTerritory || layout.IsWithin(metrics, threat.Centre, layout.DefenceRadius)));
                if (!answers || !threat.Noticed || !(threat.InTerritory || layout.IsWithin(metrics, threat.Centre, ReachFor(context, layout, threat.Kind)))
                    || Answered(context, i)
                    || (best >= 0 && threats.At(best).Urgency >= threat.Urgency))
                {
                    continue;
                }

                best = i;
            }

            return best;
        }

        private bool Answered(in AiContext context, int threat)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Defend && ThreatOf(context, tasks.At(slot)) == threat)
                {
                    return true;
                }
            }

            return false;
        }

        // Nearest free defenders into _picked until the group (with `have`) reaches the threat's strength x safetyFactor
        // (at least MinDefenders in all); preachers first against preachers.
        private int Pick(in AiContext context, BaseLayout layout, in Threat threat, int already, out GroupPower group, GroupPower have = default,
            WorldCoord? meetAt = null)
        {
            WorldCoord at = meetAt ?? threat.Centre;
            WorldCoord area = DefenderArea(context, layout, at);
            AiOperationsParameters ids = _ai.OperationsParameters;
            long needed = threat.Attackers.Strength * context.Parameters.Get(ids.SafetyFactor) / 100;
            int preachers = 0;
            if (threat.Kind == ThreatKind.PreacherConverting)
            {
                preachers = context.Parameters.Get(ids.PreachersDefend);
            }

            group = have;
            int count = 0;
            int braves = 0;
            while (count < _picked.Length && already + count < OrderLimits.MaxListedUnits && (group.Strength < needed || already + count < MinDefenders || group.Strength == 0))
            {
                bool preacherTurn = count < preachers;
                EntityId next = Nearest(context, layout, at, area, preacherTurn, count);
                if (next.IsNone && preacherTurn)
                {
                    preachers = count;
                    next = Nearest(context, layout, at, area, false, count);
                }

                if (next.IsNone && !preacherTurn)
                {
                    next = NearestOnPost(context, layout, at, area, count); // short of free soldiers: the posts give theirs (D1)
                }

                if (next.IsNone && braves < MaxBraveDefenders && meetAt == null
                    && layout.IsWithin(context.View.Map.Metrics, threat.Centre, layout.DefenceRadius)) // braves only at home, as before
                {
                    next = Nearest(context, layout, at, area, false, count, true);
                    braves++;
                }

                if (next.IsNone)
                {
                    break;
                }

                _picked[count++] = next;
                if (context.View.Entities.Units.TryRead(next, out int slot))
                {
                    group.Add(in _ai.Valuation.Power(context.View.Entities.Units.Read(slot).Definition.Value));
                }
            }

            return count;
        }

        // The nearest free soldier (or preacher) within the defence radius plus pursueCells of `area` (the base centre, or the
        // threat when it is out of the base circle), not already in _picked.
        private EntityId Nearest(in AiContext context, BaseLayout layout, WorldCoord at, WorldCoord area, bool preacher, int picked, bool braves = false)
        {
            // Defence in danger takes anyone of the role: busy, carrying wood, resting, a hut's keeper.
            UnitQuery query = new UnitQuery
            {
                Roles = DefenderRoles(preacher, braves), Resting = true, Keepers = true, Busy = true, WoodCarriers = true,
                RestingPenalty = TaskUnits.RestingPenaltyUnits,
            };
            int reach = (layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells)) * MapMetrics.UnitsPerCell;
            OwnUnits own = context.Units;
            int best = own.Nearest(in query, context.Claims, context.View.Map.Metrics, at, area, reach,
                new ReadOnlySpan<EntityId>(_picked, 0, picked));
            if (best < 0)
            {
                return EntityId.None;
            }

            return own.At(best).Id;
        }

        private static UnitRoleMask DefenderRoles(bool preacherOnly, bool bravesOnly)
        {
            if (preacherOnly)
            {
                return UnitRoleMask.Preacher;
            }

            return bravesOnly ? UnitRoleMask.Brave : UnitRoleMask.Fighters;
        }

        private void Claim(in AiContext context, AiTaskId task, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (context.Claims.OwnerOf(_picked[i]).IsPost)
                {
                    context.Claims.Take(_picked[i], ClaimOwner.ForTask(task)); // a post's unit (NearestOnPost): Defence mans the post again
                }
                else
                {
                    context.Claims.TryClaim(_picked[i], ClaimOwner.ForTask(task));
                }
            }
        }

        // An attack on the base takes the soldiers of guard and patrol posts once no free one is left: the least relevant post
        // first, its unit nearest `at` within the defence reach; never the two core posts (the settlement guard, the first
        // patrol) nor a tower's garrison. None → EntityId.None.
        private EntityId NearestOnPost(in AiContext context, BaseLayout layout, WorldCoord at, WorldCoord area, int picked)
        {
            DefencePlan plan = _ai.Defence;
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = (layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells)) * MapMetrics.UnitsPerCell;
            int bestRelevance = int.MaxValue;
            long bestDistance = long.MaxValue;
            EntityId best = EntityId.None;
            for (int i = 0; i < plan.Count; i++)
            {
                ref readonly DefencePost post = ref plan.At(i);
                if (post.Kind == DefencePostKind.Tower || post.Held == 0 || IsCore(in post) || post.Relevance > bestRelevance)
                {
                    continue;
                }

                int count = context.Claims.Collect(ClaimOwner.ForPost(post.Id), _members);
                for (int m = 0; m < count; m++)
                {
                    EntityId unit = _members[m];
                    if (Array.IndexOf(_picked, unit, 0, picked) >= 0 || !context.View.Entities.Units.TryRead(unit, out int slot))
                    {
                        continue;
                    }

                    WorldCoord position = context.View.Entities.Units.Read(slot).Transform.Position;
                    long distance = metrics.DistanceUnits(position, at);
                    if (!metrics.IsWithinUnits(position, area, reach)
                        || (post.Relevance == bestRelevance && distance >= bestDistance))
                    {
                        continue;
                    }

                    bestRelevance = post.Relevance;
                    bestDistance = distance;
                    best = unit;
                }
            }

            return best;
        }

        private sealed class DefenceFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new DefenceModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_picked);
            writer.AddArray(_units);
            writer.Add(_lastCall);
            writer.AddArray(_ambush);
            writer.Add(_lastAmbush);
            writer.AddArray(_approachCells);
            writer.AddArray(_members);
            writer.AddArray(_idle);
            writer.AddArray(_housed);
            writer.Add(_seenMapVersion);
            writer.Add(_plannedTowers);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_picked.AsSpan());
            reader.ReadArray(_units.AsSpan());
            _lastCall = reader.ReadLong();
            reader.ReadArray(_ambush.AsSpan());
            _lastAmbush = reader.ReadLong();
            reader.ReadArray(_approachCells.AsSpan());
            reader.ReadArray(_members.AsSpan());
            reader.ReadArray(_idle.AsSpan());
            reader.ReadArray(_housed.AsSpan());
            _seenMapVersion = reader.ReadInt();
            _plannedTowers = reader.ReadInt();
        }
    }
}
