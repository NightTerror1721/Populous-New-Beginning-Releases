using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Roster;
using Populous.AI.Saving;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Worship;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Military manager, waves on foot (plan F15.8a, design module <c>military</c>): every 8 turns, once past
    /// <c>firstAttackAfter</c> and <c>waveInterval</c> after the last wave, with fewer than <c>maxAttacks</c> live, it picks
    /// the nearest standing enemy whose base it knows and can walk to, and in it the remembered building worth most for the
    /// walk (Valuation; none known = the base centre). The wave takes free idle warriors, firewarriors and preachers at home (no orders, no wood carried) plus
    /// a share of braves (<c>braveShare</c>, or the AI's: all braves while it has no trained soldier, else 20 % x
    /// <c>braveUse</c>; never below <c>minBraves</c> at work), up to the wave cap (<c>bandSizeMax</c> grown by
    /// <c>waveGrowth</c> a wave, at most <c>maxWaveSize</c>), at least <c>bandSizeMin</c>, and leaves only when its strength
    /// reaches <c>minForceRatio</c> of the enemy units known round the target (a known guard tower counts as one firewarrior). Its squad rallies at the edge of the
    /// defence radius towards the target. With <c>shamanJoins</c> the shaman follows the squad (ShamanModule) and, with
    /// <c>maxAttackSpells</c>, an opener is planned on the target (SpellsModule.Attack, plan F15.9c), then release and buff
    /// spells (SpellsModule.Support, F15.9d). With a strategist (F15.11a-3) waves leave only under an Attack or Harass goal
    /// (Harass halves the wave cap, not below <c>bandSizeMin</c>), only to the tribe it drew, which it draws again after each
    /// wave; the finale ignores the goal. GiveUp (F15.11a-4) runs the finale as the last stand. With <c>waveSync</c> (F15.11a-4b) a wave an ally launched lately is joined at once, on its target.
    /// </summary>
    public sealed partial class MilitaryModule : IAiModule, Ports.IMissionRunner
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new MilitaryFactory();

        /// <summary>The share of braves the AI puts in a wave that has trained soldiers, before <c>braveUse</c>.</summary>
        public const int DoctrineBraveShare = 20;

        /// <summary>Reason of the trace Decision a planned wave records (A = units, B = enemy tribe); Lua's OnAiWavePlanned later.</summary>
        public const ushort WavePlannedReason = 1;

        /// <summary>A due wave not seen waiting for this long (other exits in between) starts its <c>prepTimeout</c> again (4 s).</summary>
        public const int DueGapTicks = 192;

        /// <summary>Reason of the trace Decision a due wave records when <c>prepTimeout</c> drops it (A = units it had).</summary>
        public const ushort PrepExpiredReason = 2;

        /// <summary>Reason of the trace Decision of a wave against a rival worshipping the victory gargoyle (A = its %, B = it).</summary>
        public const ushort ContestReason = 3;

        /// <summary>The shortest wait between waves that <c>intervalShrink</c> reaches (90 s).</summary>
        public const int MinIntervalTicks = 4320;

        /// <summary>The wait between two waves while pressing a beaten tribe (<c>pressRatio</c>; 45 s).</summary>
        public const int PressIntervalTicks = 2160;

        /// <summary>Enemy units remembered this far beyond <c>engageRadius</c> of the target count as its defence.</summary>
        public const int DefenceMarginCells = 8;

        /// <summary>Share (percent) of a known enemy brave's dps and health counted in the defence a wave must beat.</summary>
        public const int BraveDefencePercent = 50;

        /// <summary>A raid skips buildings within this many cells of a known tower and counts soldiers this close.</summary>
        public const int ExposedCells = 8;

        /// <summary>Radius of the target board's cluster round a building (clusterValue), in cells.</summary>
        public const int ClusterCells = 12;

        /// <summary>Score factor of the buildings a tactic's <see cref="WaveTarget"/> favours (towers, training).</summary>
        public const int FavouredFactor = 8;

        private readonly TribeAi _ai;
        private readonly EntityId[] _picked = new EntityId[OrderLimits.MaxListedUnits];
        private readonly int[] _postTaken = new int[DefencePlan.Capacity]; // units a post sweep took from each post (YieldsToWave)
        private long _prepareAt; // next PrepareOpener
        private int _prepared = -1; // the opener PrepareOpener asked a charge for (its want is dropped when the pick changes)
        private int _waves;
        private long _nextWave;
        private long _lastLaunch = long.MinValue / 2; // last big wave (raids left out, like _nextWave): pressRatio paces from it
        private bool _finaleDone;
        private bool _shaped;
        private WaveSpec _shape;
        private long _answered = -1;
        private long _dueSince = -1; // first think a due wave could not leave (prepTimeout), −1 = none pending
        private long _dueLast; // last think it still could not leave: a gap (blocked elsewhere, AtLimit…) restarts the deadline
        private int _forcedRole = -1; // a script's doctrine for the wave being launched (ScriptAttack), −1 = by Doctrine
        private AiTaskId _launched; // the task the last Launch made
        private TribeId _joined;

        private MilitaryModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Military;

        /// <inheritdoc />
        public int PeriodTurns => 8;

        /// <summary>Waves launched so far (raids, <see cref="Tactics.WaveSpec.Small"/>, not counted).</summary>
        public int Waves => _waves;

        /// <summary>The first think a due wave could not leave (prepTimeout), −1 = none pending. Diagnostics only.</summary>
        public long DueSince => _dueSince;

        /// <summary>Why the last think launched no wave (<see cref="AiWait.None"/> = it launched one). Diagnostics only.</summary>
        public AiWait Wait { get; private set; }

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            BaseLayout layout = _ai.Base;
            int finaleAt = context.Parameters.Get(ids.FinaleAt);
            bool lastStand = _ai.StrategyState.Active && _ai.StrategyState.Posture == Strategy.Posture.GiveUp;
            bool finale = !_finaleDone && ((finaleAt >= 0 && context.Tick >= finaleAt) || lastStand); // GiveUp: the last stand
            Wait = AiWait.NoBase;
            if (!layout.HasCentre)
            {
                return;
            }

            if (ContestVictorySite(context))
            {
                Wait = AiWait.None;
                return;
            }

            Strategy.StrategyState strategy = _ai.StrategyState;
            IWaveSource tactics = Tactics();
            _shaped = false;
            if (!finale && tactics != null)
            {
                _shaped = tactics.TryWave(out _shape); // with tactics, waves are theirs
            }

            if (!finale && strategy.Active && !strategy.AllowsWaves && !_shaped)
            {
                Wait = AiWait.Strategy;
                return; // the strategist has no Attack or Harass goal (a tactic serving Defend still sends its wave)
            }

            int pressing = finale ? 0 : -1; // -1 = not measured yet: Pressing walks every unit, so only when a wait hangs on it
            int live = finale ? 0 : Live(context);
            int maxAttacks = context.Parameters.Get(ids.MaxAttacks);
            if (!finale && (live > maxAttacks || (live == maxAttacks && !Press(context, ref pressing))))
            {
                Wait = AiWait.AtLimit;
                return;
            }

            bool joining = !finale && strategy.Active && JoinsAllyWave(context);
            if (joining)
            {
                _shaped = false; // an ally's wave: not the tactic's
            }

            if (!finale && !joining && tactics != null && !_shaped && tactics.Covers(context) && !Press(context, ref pressing))
            {
                Wait = AiWait.Tactic;
                return; // no tactic wants a wave now (one covers the goal)
            }

            bool now = _shaped && (_shape.Now || _shape.Small);
            long next = _nextWave;
            if (!finale && !joining && !now && context.Tick < next && context.Tick >= _lastLaunch + context.Clock.Ticks(PressIntervalTicks) && Press(context, ref pressing))
            {
                next = _lastLaunch + context.Clock.Ticks(PressIntervalTicks); // pressing a beaten tribe: the next wave after PressIntervalTicks
            }

            // A beaten tribe is finished at once (finishPeople): neither the first attack's date nor the wave's.
            bool finishing = strategy.Active && EnemyPlace.IsBeaten(context, strategy.Target)
                && context.Tick >= _lastLaunch + context.Clock.Ticks(PressIntervalTicks);
            if (!finale && !joining && !now && !finishing && (context.Tick < context.Parameters.Get(ids.FirstAttackAfter) || context.Tick < next))
            {
                Wait = AiWait.TooSoon;
                _dueSince = -1;
                PrepareOpener(context, layout, System.Math.Max(next, context.Parameters.Get(ids.FirstAttackAfter)));
                return;
            }

            var drawer = _ai.Ports.Strategist;
            if (finale && strategy.Active && drawer != null && !drawer.IsTargetCandidate(context))
            {
                drawer.DrawTarget(context); // the finale goes even without an attack goal
            }

            if (!PickTarget(context, layout, out TribeId enemy, out WorldCoord target, out EntityId targetEntity, out RoutePlan route))
            {
                Wait = AiWait.NoTarget;
                if (finale && strategy.Active && drawer != null)
                {
                    drawer.DrawTarget(context); // its target has no route now: another one for the next try
                }

                return;
            }

            int count = PickForce(context, layout, finale);
            Wait = AiWait.FewUnits;
            if (finale)
            {
                if (count > 0 && ReadyFleet(context, route.Mode, ref count))
                {
                    Launch(context, layout, enemy, target, targetEntity, count, route);
                    _finaleDone = true;
                }

                return;
            }

            int fewest = context.Parameters.Get(ids.BandSizeMin);
            if (IsVehicle(route.Mode) && count * 2 >= fewest && _ai.Ports.Fleet is IFleetPlanner fleet)
            {
                // Ask for the fleet once a wave is due and half its band is there, not only once the wave is strong
                // enough: a hut and its vehicles take minutes, and the ask is what makes Transport build them. Reaching
                // here already means the strategist allows waves and no tactic covers the goal without one.
                fleet.RequestFleet(route.Mode, System.Math.Max(count, fewest), context.Tick + context.Clock.Ticks(TransportModule.RequestTicks));
            }

            if (_shaped)
            {
                fewest = System.Math.Max(fewest, _shape.MinCount);
                if (_shape.MaxCount > 0)
                {
                    fewest = System.Math.Min(fewest, _shape.MaxCount);
                }
            }

            if (count < fewest)
            {
                Overdue(context, layout, count, fewest);
                return;
            }

            Wait = AiWait.TooWeak;

            long own = SquadRunner.StrengthOf(context, _picked, count);
            if (own * 100 < EnemyDefence(context, enemy, target) * context.Parameters.Get(ids.MinForceRatio))
            {
                Overdue(context, layout, count, fewest);
                return; // too weak: wait for more soldiers
            }

            count = TrimToRatio(context, enemy, count);
            if (!joining)
            {
                TryOtherWay(context, layout, enemy, target, count, ref route);
            }

            Wait = AiWait.Fleet;
            if (ReadyFleet(context, route.Mode, ref count))
            {
                Wait = AiWait.None;
                if (Launch(context, layout, enemy, target, targetEntity, count, route, joining) && joining)
                {
                    _answered = _ai.Shared.Allies.WaveTick(_joined);
                }
            }
        }

        // waveSync: an allied AI (or the partner) launched a wave of its own (not an answer) within waveSync ticks that this
        // tribe has not answered yet: its target becomes ours and the wave waits skip firstAttackAfter and the interval.
        private bool JoinsAllyWave(in AiContext context)
        {
            int window = context.Parameters.Get(_ai.MilitaryParameters.WaveSync);
            if (window <= 0 || !(_ai.Ports.Strategist is ITargetChooser strategist))
            {
                return false;
            }

            Strategy.AllyBoard board = _ai.Shared.Allies;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId ally = TribeId.FromRaw(raw);
                long tick = board.WaveTick(ally);
                bool friend = ally == _ai.StrategyState.Partner || context.View.Relations.IsAllied(ally, context.Tribe);
                if (ally == context.Tribe || !friend || tick < 0 || board.WaveAnswered(ally) || tick <= _answered
                    || context.Tick - tick > window || !strategist.TryAdopt(context, board.WaveTarget(ally)))
                {
                    continue;
                }

                _joined = ally;
                return true;
            }

            return false;
        }

        /// <summary>
        /// The wait after wave <paramref name="waves"/>: <c>waveInterval</c> shrunk by <c>intervalShrink</c> a wave, not below
        /// <paramref name="minInterval"/> (<see cref="MinIntervalTicks"/> at the match rate).
        /// </summary>
        public static long IntervalAfter(int waves, int interval, int shrink, long minInterval = MinIntervalTicks)
        {
            long wait = interval;
            for (int w = 0; w < waves && wait > minInterval; w++)
            {
                wait = wait * (100 - shrink) / 100;
            }

            if (wait < minInterval)
            {
                wait = System.Math.Min(interval, minInterval);
            }

            return wait;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Kind == AiTaskKind.Attack)
            {
                int slot = _ai.Squads.IndexOf(task.Id);
                if (slot >= 0)
                {
                    DropSpellNeeds(context, slot);
                }

                _ai.Squads.Remove(task.Id);
            }

            Tactics()?.WaveEnded(task, context); // waves and missions a tactic started
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_waves);
            hasher.Add(_nextWave);
            hasher.Add(_lastLaunch);
            hasher.Add(_prepareAt);
            hasher.Add(_prepared);
            hasher.Add(_finaleDone);
            hasher.Add(_answered);
            hasher.Add((uint)_joined.Raw);
            if (_dueSince >= 0)
            {
                hasher.Add(_dueSince); // prepTimeout: hashed only while pending, like the squads' watchdogs
                hasher.Add(_dueLast);
            }
        }

        // A due wave that cannot leave (too few, too weak) for prepTimeout ticks takes the alternative: what is gathered (at
        // least half the band) raids an exposed building of the target tribe when strong enough against it (it counts as a
        // wave: pacing and intervalShrink, unlike a tactic's Small raid); otherwise the wave is dropped: the next try after
        // PressIntervalTicks, at a newly drawn target. A tactic's own wave gets the same: the tactic, not launched, expires and
        // waits (tacticRetryDelay).
        private void Overdue(in AiContext context, BaseLayout layout, int count, int fewest)
        {
            int limit = context.Parameters.Get(_ai.MilitaryParameters.PrepTimeout);
            if (limit <= 0)
            {
                return;
            }

            long gap = context.Tick - _dueLast;
            _dueLast = context.Tick;
            if (_dueSince < 0 || gap > context.Clock.Ticks(DueGapTicks))
            {
                _dueSince = context.Tick; // a new wait (a wave blocked for minutes by AtLimit or NoTarget kept the old start)
                return;
            }

            if (context.Tick - _dueSince < limit)
            {
                return;
            }

            _dueSince = -1;
            if (count * 2 >= fewest && count > 0)
            {
                _shape = WaveSpec.Default(-1, TacticId.None);
                _shape.Target = WaveTarget.Exposed;
                _shaped = true;
                if (PickTarget(context, layout, out TribeId enemy, out WorldCoord target, out EntityId targetEntity, out RoutePlan route)
                    && !IsVehicle(route.Mode)
                    && SquadRunner.StrengthOf(context, _picked, count) * 100
                       >= EnemyDefence(context, enemy, target) * context.Parameters.Get(_ai.MilitaryParameters.MinForceRatio))
                {
                    count = TrimToRatio(context, enemy, count);
                    if (Launch(context, layout, enemy, target, targetEntity, count, route))
                    {
                        Wait = AiWait.None;
                        return;
                    }
                }

                _shaped = false;
            }

            _nextWave = context.Tick + context.Clock.Ticks(PressIntervalTicks);
            context.Trace.Record(context.Tick, Id, AiTraceKind.Decision, 0, PrepExpiredReason, count, 0);
            if (_ai.StrategyState.Active && _ai.Ports.Strategist is ITargetChooser strategist)
            {
                strategist.DrawTarget(context); // another target for the next try
            }
        }

        /// <summary>Share of a site's needed worship a rival must have done there for the AI to attack it (plan F19.6 §9.4).</summary>
        public const int ContestPercent = 25;

        // The victory gargoyle (plan F19.6 §9.4): a rival (by what a human sees on its bar) past ContestPercent there, and
        // ahead of this tribe, is attacked at the site at once with the free soldiers, unless a wave already goes for it.
        // victorySite 0 = ignored. No state: the live wave is found by its target.
        private bool ContestVictorySite(in AiContext context)
        {
            if (context.Parameters.Get(_ai.OperationsParameters.VictorySite) == 0)
            {
                return false;
            }

            IWorldView view = context.View;
            for (int trigger = 0; trigger < view.Triggers.Count; trigger++)
            {
                if (!WorshipSites.WinsMatch(view, trigger))
                {
                    continue;
                }

                EntityId site = view.SiteBindings.SiteOf(trigger);
                if (site.IsNone || !TaskUnits.TryPosition(view, site, out WorldCoord at) || Targets(context, at))
                {
                    continue;
                }

                int own = WorshipSites.PercentOf(view, trigger, context.Tribe);
                TribeId leader = TribeId.Neutral;
                int best = Math.Max(ContestPercent - 1, own);
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    var tribe = TribeId.FromRaw((byte)raw);
                    int done = view.Relations.AreEnemies(context.Tribe, tribe) ? WorshipSites.PercentOf(view, trigger, tribe) : 0;
                    if (done > best)
                    {
                        best = done;
                        leader = tribe;
                    }
                }

                if (leader.IsNeutral)
                {
                    continue;
                }

                var spec = new AiAttackSpec { Enemy = leader, At = at, HasPoint = true, Target = EntityId.None, Doctrine = Squads.SquadRole.Assault };
                if (!ScriptAttack(context, in spec).IsNone)
                {
                    context.Trace.Record(context.Tick, Id, AiTraceKind.Decision, 0, ContestReason, best, leader.Raw);
                    return true;
                }
            }

            return false;
        }

        // True when a live attack goes for the site's point.
        private static bool Targets(in AiContext context, WorldCoord at)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Attack && tasks.At(slot).TargetPoint == at)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A script's attack (<see cref="IAiControl.Attack"/>): on foot, now, with the free soldiers the AI would take (at most
        /// <see cref="AiAttackSpec.Size"/>), at the spec's target, point or the enemy's known base.
        /// </summary>
        public AiTaskId ScriptAttack(in AiContext context, in AiAttackSpec spec)
        {
            BaseLayout layout = _ai.Base;
            IWorldView view = context.View;
            if (!layout.HasCentre || !view.Relations.AreEnemies(context.Tribe, spec.Enemy) || !ScriptTarget(context, in spec, out WorldCoord target)
                || !context.Map.Reachable(view, HomeLand.Point(context, layout), target, MoveDomain.Foot))
            {
                return AiTaskId.None;
            }

            _shape = WaveSpec.Default(-1, TacticId.None);
            _shape.MaxCount = spec.Size > 0 ? spec.Size : -1;
            _shape.Small = spec.Doctrine == SquadRole.Raid;
            _shaped = true;
            _forcedRole = (int)ScriptDoctrine(spec.Doctrine);
            _launched = AiTaskId.None;
            int count = PickForce(context, layout, false);
            bool launched = count > 0 && Launch(context, layout, spec.Enemy, target, spec.Target, count, new RoutePlan(AttackMode.Foot, 0, 0, -1, -1));
            _shaped = false;
            _forcedRole = -1;
            return launched ? _launched : AiTaskId.None;
        }

        private static SquadRole ScriptDoctrine(SquadRole asked)
        {
            if (asked == SquadRole.Raid || asked == SquadRole.Finish)
            {
                return asked;
            }

            return SquadRole.Assault;
        }

        // Where a script's attack goes: its target entity where it stands now (a script knows the map), its point, or the
        // enemy's base centre as the tribe knows it.
        private bool ScriptTarget(in AiContext context, in AiAttackSpec spec, out WorldCoord target)
        {
            IWorldView view = context.View;
            target = default;
            if (!spec.Target.IsNone)
            {
                if (spec.Target.Kind == EntityKind.Building && view.Entities.Buildings.TryRead(spec.Target, out int building)
                    && view.Entities.Buildings.Read(building).Owner == spec.Enemy)
                {
                    target = view.Entities.Buildings.Read(building).Transform.Position;
                    return true;
                }

                if (spec.Target.Kind == EntityKind.Unit && view.Entities.Units.TryRead(spec.Target, out int unit)
                    && view.Entities.Units.Read(unit).Owner == spec.Enemy)
                {
                    target = view.Entities.Units.Read(unit).Transform.Position;
                    return true;
                }

                return false;
            }

            if (spec.HasPoint)
            {
                target = view.Map.Metrics.Wrap(spec.At);
                return true;
            }

            EnemyEstimate estimate = _ai.Knowledge.Estimate(spec.Enemy, context.Tick, view.Map.Metrics);
            target = estimate.BaseCentre;
            return estimate.HasBase;
        }

        // The tactic runner when the strategist is active and the runner is on (null = Military's own rules).
        private IWaveSource Tactics()
        {
            if (!_ai.StrategyState.Active || !_ai.IsModuleEnabled(AiModuleId.Tactics))
            {
                return null;
            }

            return _ai.Ports.Tactics;
        }

        // pressRatio: the own soldiers (all, wherever they are) against every unit known of the strategist's target tribe
        // (braves at BraveDefencePercent): a beaten tribe is pressed with waves one after another until it falls. The wave's
        // doctrine: a tactic's small raid harasses; a wave at the strategist's target while pressing it (pressRatio: beaten)
        // finishes it; anything else assaults.
        private SquadRole Doctrine(in AiContext context, TribeId enemy)
        {
            if (_forcedRole >= 0)
            {
                return (SquadRole)_forcedRole;
            }

            if (_shaped && _shape.Small)
            {
                return SquadRole.Raid;
            }

            if (_ai.StrategyState.Active && _ai.StrategyState.Target == enemy && Pressing(context))
            {
                return SquadRole.Finish;
            }

            return SquadRole.Assault;
        }

        private bool Press(in AiContext context, ref int pressing)
        {
            if (pressing < 0)
            {
                pressing = Pressing(context) ? 1 : 0;
            }

            return pressing == 1;
        }

        private bool Pressing(in AiContext context)
        {
            int ratio = context.Parameters.Get(_ai.MilitaryParameters.PressRatio);
            Strategy.StrategyState strategy = _ai.StrategyState;
            if (ratio <= 0 || !strategy.Active || strategy.Target.IsNeutral)
            {
                return false;
            }

            var own = default(GroupPower);
            Roster.OwnUnits units = _ai.Units;
            for (int u = 0; u < units.Count; u++)
            {
                ref readonly Roster.OwnUnit unit = ref units.At(u);
                if (unit.Role != UnitRole.Brave && unit.Role != UnitRole.Shaman && unit.Role != UnitRole.Spy)
                {
                    own.Add(in _ai.Valuation.Power(unit.Definition.Value));
                }
            }

            if (own.Count < context.Parameters.Get(_ai.MilitaryParameters.BandSizeMin))
            {
                return false;
            }

            var enemy = default(GroupPower);
            var known = new KnownEnemyCursor(_ai.Knowledge, context.View, strategy.Target, EntityKind.Unit);
            while (known.MoveNext())
            {
                ref readonly UnitPower power = ref _ai.Valuation.Power(known.Current.Definition);
                if (context.View.Definitions.Unit(DefinitionIndex.FromInt(known.Current.Definition)).Role == UnitRole.Brave)
                {
                    enemy.Add(power.DpsUnits * BraveDefencePercent / 100, power.DpsBuildings * BraveDefencePercent / 100, power.Health * BraveDefencePercent / 100);
                }
                else
                {
                    enemy.Add(in power);
                }
            }

            if (enemy.Count == 0)
            {
                // Nobody of theirs in sight: nothing to measure against, unless their count says only a few are left
                // (huntRemnant): then they are pressed and hunted wherever they hide.
                return IsRemnant(context, strategy.Target);
            }

            return own.Strength * 100 >= enemy.Strength * ratio;
        }

        /// <summary>
        /// True while <paramref name="enemy"/> is down to its last people (huntRemnant): at most that many left by the count a
        /// human sees, though it may still have many buildings. Its Finish waves then hunt the people it knows of before its
        /// buildings (<see cref="AttackTaskHandler"/>): killing them is what ends the tribe.
        /// </summary>
        public static bool IsRemnant(in AiContext context, TribeId enemy)
        {
            int remnant = context.Parameters.Get(context.Ai.MilitaryParameters.HuntRemnant);
            return remnant > 0 && !enemy.IsNeutral && context.Knowledge.PeopleOf(enemy) <= remnant;
        }

        private static int Live(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            int live = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Attack)
                {
                    live++;
                }
            }

            return live;
        }

        private bool Launch(in AiContext context, BaseLayout layout, TribeId enemy, WorldCoord target, EntityId targetEntity, int count, in RoutePlan route,
            bool answer = false)
        {
            if (_shaped && _shape.NeedsOpener
                && !(context.Ai.Ports.Spells is ISpellPlanner spells && spells.PlanOpener(context, target, context.Tick, out _)))
            {
                return false; // siege magic: no opener worth its mana on this target (no task made)
            }

            if (_shaped && _shape.NeedsRelease && !ReleasePlanned(context, enemy, target, count, departure: context.Tick))
            {
                return false; // angel release: no release spell worth its mana for this wave (no task made)
            }

            if (!context.Ai.TryCreateTask(AiTaskKind.Attack, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            SquadRole role = Doctrine(context, enemy);
            var squad = new Squad
            {
                Task = task,
                Role = role,
                NoRetreat = role == SquadRole.Raid, // harass: no retreat, building to building
                State = SquadState.Gather,
                Rally = RallyPoint(context, layout, target),
                Target = target,
                TargetEntity = targetEntity,
                Home = HomeLand.Point(context, layout),
                Since = context.Tick,
                Enemy = enemy,
                HoldUntil = context.Tick + context.Parameters.Get(_ai.MilitaryParameters.TelegraphTime),
            };
            if (route.Mode == AttackMode.Boat)
            {
                squad.Mode = route.Mode;
                squad.Rally = ByTheBoats(context, route.ByCoast ? route.Quay : squad.Rally);
                squad.Landing = route.ByCoast ? route.Landing : target;
                if (!route.ByCoast && route.Link >= 0 && route.Link < context.Map.CoastCount)
                {
                    squad.Landing = context.Map.CoastAt(route.Link).Land;
                }
            }
            else if (route.Mode == AttackMode.Balloon)
            {
                squad.Mode = route.Mode;
                LandBalloons(context, ref squad);
            }

            if ((!_shaped || _shape.Spells) && !route.IsExtra) // she stays for the waves by the best way: with the others she casts less
            {
                PlanSpells(context, ref squad, enemy, count);
            }

            if (_shaped && _shape.NeedsOpener && !squad.HasOpener)
            {
                context.Ai.CancelTask(task); // siege magic: no opener worth its mana yet
                return false;
            }

            if (_shaped && _shape.NeedsRelease && !HasRelease(squad.SpellPlan))
            {
                context.Ai.CancelTask(task); // angel release: the plan left the release spell out
                return false;
            }
            if (!_ai.Squads.TryAdd(in squad, out _))
            {
                context.Ai.CancelTask(task);
                return false;
            }

            _launched = task;
            ref AiTask created = ref context.Tasks.Get(task);
            created.TargetTribe = enemy;
            created.TargetPoint = squad.Target;
            created.TargetEntity = squad.TargetEntity;
            if (TakesHer(context, in squad, count, out EntityId shaman) && context.Ai.TakeUnit(shaman, task))
            {
                count--;
            }

            for (int i = 0; i < count; i++)
            {
                context.Ai.TakeUnit(_picked[i], task); // free, or a post's unit (YieldsToWave): an emptied post task ends
            }

            AiMilitaryParameters ids = _ai.MilitaryParameters;
            bool scripted = _forcedRole >= 0; // a script's attack leaves the AI's own waves alone: pacing, pending wave, target
            if (!scripted)
            {
                _dueSince = -1;
            }

            if (!scripted && (!_shaped || !_shape.Small))
            {
                if (!route.IsExtra)
                {
                    _lastLaunch = context.Tick;
                    _nextWave = context.Tick + IntervalAfter(_waves, context.Parameters.Get(ids.WaveInterval), context.Parameters.Get(ids.IntervalShrink),
                        context.Clock.Ticks(MinIntervalTicks));
                }

                _waves++; // a raid leaves the big waves' pacing alone, and so does one by another way on top of them
            }

            context.Trace.Record(context.Tick, Id, AiTraceKind.Decision, task.Value, WavePlannedReason, count, enemy.Raw);
            _ai.Shared.Allies.WaveLaunched(context.Tribe, enemy, context.Tick, answer);
            if (_shaped)
            {
                if (!scripted)
                {
                    Tactics()?.WaveLaunched(in _shape, task, enemy, context.Tick);
                }

                _shaped = false;
            }

            if (!scripted && _ai.StrategyState.Active && _ai.Ports.Strategist is ITargetChooser strategist)
            {
                strategist.DrawTarget(context); // the next wave's target (design: drawn before each wave)
            }

            return true;
        }

        private sealed class MilitaryFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new MilitaryModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_picked);
            writer.AddArray(_postTaken);
            writer.Add(_prepareAt);
            writer.Add(_prepared);
            writer.Add(_waves);
            writer.Add(_nextWave);
            writer.Add(_lastLaunch);
            writer.Add(_finaleDone);
            writer.Add(_shaped);
            _shape.WriteState(writer);
            writer.Add(_answered);
            writer.Add(_dueSince);
            writer.Add(_dueLast);
            writer.Add(_forcedRole);
            writer.Add(_launched);
            writer.Add(_joined);
            writer.Add((byte)Wait);
            writer.Add(LastMission);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_picked.AsSpan());
            reader.ReadArray(_postTaken.AsSpan());
            _prepareAt = reader.ReadLong();
            _prepared = reader.ReadInt();
            _waves = reader.ReadInt();
            _nextWave = reader.ReadLong();
            _lastLaunch = reader.ReadLong();
            _finaleDone = reader.ReadBool();
            _shaped = reader.ReadBool();
            _shape.ReadState(reader);
            _answered = reader.ReadLong();
            _dueSince = reader.ReadLong();
            _dueLast = reader.ReadLong();
            _forcedRole = reader.ReadInt();
            _launched = reader.ReadAiTaskId();
            _joined = reader.ReadTribeId();
            Wait = (Populous.AI.AiWait)reader.ReadByte();
            LastMission = reader.ReadAiTaskId();
        }
    }
}
