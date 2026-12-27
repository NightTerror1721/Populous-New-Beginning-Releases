using System;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Strategy;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// The tactic runner (plan F15.11b, design module <c>tactics</c>). Thinks right after the strategist, only while it is
    /// active. Every 4 turns it advances the running plans; every <see cref="PickEveryTurns"/> turns (and as soon as a run
    /// ends) it starts one more tactic while fewer than <c>maxTactics</c> run: the implemented ones with tier up to
    /// <c>tacticTier</c> that serve one of the strategist's goals, are off cooldown and possible, drawn by suitability x weight
    /// (character-listed 100, others <c>tacticOffList</c>, or the script's) x adaptation factor / 100. One offensive tactic
    /// at a time. Wave steps are carried out by Military (<see cref="TryWave"/>); results feed <see cref="TacticStats"/>.
    /// </summary>
    public sealed class TacticsModule : IAiModule, Ports.IWaveSource
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new TacticsFactory();

        /// <summary>Most runs at once (the cap of <c>maxTactics</c>).</summary>
        public const int MaxRuns = 4;

        /// <summary>A wave step not launched within this (1 minute) expires.</summary>
        public const int WaveWaitTicks = 2880;

        /// <summary>Turns between two picks.</summary>
        public const int PickEveryTurns = 32;

        /// <summary>Trace reason of a start (subject = tactic; A = score, B = enemy raw).</summary>
        public const ushort StartedReason = 14;

        /// <summary>Trace reason of an end (subject = tactic; A = <see cref="TacticOutcome"/>, B = enemy raw).</summary>
        public const ushort EndedReason = 15;

        private readonly TribeAi _ai;
        private readonly AiTacticParameters _ids;
        private readonly TacticRun[] _runs = new TacticRun[MaxRuns];
        private readonly bool[] _used = new bool[MaxRuns];
        private readonly TacticPlan[] _plans = new TacticPlan[MaxRuns];
        private readonly long[] _cooldownUntil = new long[TacticLibrary.Count];
        private readonly int[] _weights = new int[TacticLibrary.Count];
        private readonly bool[] _listed = new bool[TacticLibrary.Count];
        private readonly long[] _scores = new long[TacticLibrary.Count];
        private readonly bool[] _makesWaves = new bool[TacticLibrary.Count];
        private AiCharacter _listedFor;
        private bool _listedBuilt;
        private long _nextPickTurn;
        private int _ownLost;
        private TacticFacts _facts;

        private TacticsModule(TribeAi ai)
        {
            _ai = ai;
            _ids = ai.TacticParameters;
            for (int i = 0; i < MaxRuns; i++)
            {
                _plans[i] = new TacticPlan();
            }

            for (int t = 0; t < _weights.Length; t++)
            {
                _weights[t] = -1;
            }

            var scratch = new TacticPlan();
            for (int t = 1; t < TacticLibrary.Count; t++)
            {
                ITactic tactic = TacticLibrary.Tactic((TacticId)t);
                if (tactic == null)
                {
                    continue;
                }

                scratch.Clear();
                tactic.Plan(scratch);
                for (int i = 0; i < scratch.Count; i++)
                {
                    _makesWaves[t] |= scratch[i].Kind == TacticStepKind.Wave || scratch[i].Kind == TacticStepKind.Send;
                }
            }
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Tactics;

        /// <inheritdoc />
        public int PeriodTurns => 4;

        /// <summary>Results and adaptation factors.</summary>
        public TacticStats Stats { get; } = new TacticStats();

        /// <summary>The facts of the last think.</summary>
        public ref readonly TacticFacts Facts => ref _facts;

        /// <summary>Runs in progress.</summary>
        public int Running
        {
            get
            {
                int count = 0;
                for (int i = 0; i < MaxRuns; i++)
                {
                    if (_used[i])
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>True if <paramref name="tactic"/> is running.</summary>
        public bool IsRunning(TacticId tactic) => Find(tactic) >= 0;

        /// <summary>The run in slot <paramref name="slot"/> (check <see cref="IsUsed"/>).</summary>
        public ref readonly TacticRun RunAt(int slot) => ref _runs[slot];

        /// <summary>True if slot <paramref name="slot"/> holds a run.</summary>
        public bool IsUsed(int slot) => _used[slot];

        /// <summary>
        /// The weight of <paramref name="tactic"/> (0-100, 0 = never): the script's, else 100 if the character lists it (or there
        /// is no character), else <c>tacticOffList</c>.
        /// </summary>
        public int Weight(TacticId tactic, in AiContext context)
        {
            int t = (int)tactic;
            if (t <= 0 || t >= _weights.Length)
            {
                return 0;
            }

            if (_weights[t] >= 0)
            {
                return _weights[t];
            }

            AiCharacter character = _ai.Character;
            if (character == null)
            {
                return 100;
            }

            RefreshListed(character);
            if (_listed[t])
            {
                return 100;
            }

            return context.Parameters.Get(_ids.TacticOffList);
        }

        /// <summary>Sets the weight of <paramref name="tactic"/> (0-100, 0 = never; below 0 = back to the character's).</summary>
        public void SetWeight(TacticId tactic, int weight)
        {
            if ((int)tactic > 0 && (int)tactic < _weights.Length)
            {
                _weights[(int)tactic] = System.Math.Min(100, System.Math.Max(-1, weight));
            }
        }

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            if (simEvent.Kind != SimEventKinds.BuildingDestroyed)
            {
                return;
            }

            BuildingDestroyedEvent destroyed = BuildingDestroyedEvent.Read(simEvent);
            if (destroyed.Owner == context.Tribe && destroyed.Cause != CollapseCause.Dismantle)
            {
                _ownLost++; // not our own dismantling
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            if (!_ai.StrategyState.Active)
            {
                return; // no strategist: Military keeps its own rules
            }

            BuildFacts(context);
            bool running = false;
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot])
                {
                    Advance(slot, context);
                    running |= _used[slot];
                }
            }

            if (running)
            {
                ApplySettings(); // follows changes below the Tactic layer (character, skill, opening)
            }

            if (_ai.Strategy == StrategyMode.Script || _ai.Strategy == StrategyMode.Frozen || _ai.Turn < _nextPickTurn)
            {
                return;
            }

            _nextPickTurn = _ai.Turn + PickEveryTurns;
            TryStart(context);
        }

        /// <summary>
        /// True if a tactic with wave steps serving the strategist's military goal runs, or an implemented one within
        /// <c>tacticTier</c> that serves that goal is possible now (whatever its weight or cooldown). Tactics without waves
        /// (missions, defence) never cover it. False = no tactic covers the goal (a Harass goal after the early
        /// tactics, an Attack goal with braves only): Military sends its own waves meanwhile.
        /// </summary>
        public bool Covers(in AiContext context)
        {
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot] && _makesWaves[(int)_runs[slot].Tactic] && TacticLibrary.Info(_runs[slot].Tactic).Serves(_facts.MilitaryGoal))
                {
                    return true;
                }
            }

            int tier = context.Parameters.Get(_ids.TacticTier);
            for (int t = 1; t < TacticLibrary.Count; t++)
            {
                TacticInfo info = TacticLibrary.Info((TacticId)t);
                ITactic tactic = TacticLibrary.Tactic((TacticId)t);
                if (tactic != null && _makesWaves[t] && info.Tier <= tier && (info.Tags & TacticTags.Reaction) == 0
                    && info.Serves(_facts.MilitaryGoal) && tactic.IsPossible(_facts))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The wave the first run waiting on a Wave step asks for (Military launches it and calls <see cref="WaveLaunched"/>).
        /// False when no run wants a wave: with an active strategist, Military then sends none of its own.
        /// </summary>
        public bool TryWave(out WaveSpec wave)
        {
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (!_used[slot] || !_runs[slot].Wave.IsNone || _runs[slot].Step >= _plans[slot].Count)
                {
                    continue;
                }

                TacticStep step = _plans[slot][_runs[slot].Step];
                if (step.Kind != TacticStepKind.Wave && step.Kind != TacticStepKind.Send)
                {
                    continue;
                }

                wave = WaveSpec.Default(slot, _runs[slot].Tactic);
                TacticLibrary.Tactic(_runs[slot].Tactic).Shape(step.Arg, ref wave);
                return true;
            }

            wave = default;
            return false;
        }

        /// <summary>
        /// Military launched the wave <paramref name="spec"/> asked for, as <paramref name="task"/>, against
        /// <paramref name="enemy"/> at <paramref name="tick"/>. A Send step moves on at once; a Wave step waits for the task.
        /// </summary>
        public void WaveLaunched(in WaveSpec spec, AiTaskId task, TribeId enemy, long tick)
        {
            int slot = spec.Run;
            if (slot < 0 || slot >= MaxRuns || !_used[slot] || _runs[slot].Tactic != spec.Tactic)
            {
                return;
            }

            _runs[slot].Enemy = enemy;
            _runs[slot].Launched = true;
            if (_runs[slot].Step < _plans[slot].Count && _plans[slot][_runs[slot].Step].Kind == TacticStepKind.Send)
            {
                _runs[slot].Step++;
                _runs[slot].StepSince = tick;
                return;
            }

            _runs[slot].Wave = task;
        }

        /// <summary>A task of Military ended: the run whose wave or mission it was moves on (succeeded) or fails.</summary>
        public void WaveEnded(in AiTask task, in AiContext context)
        {
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (!_used[slot] || _runs[slot].Wave != task.Id)
                {
                    continue;
                }

                _runs[slot].Wave = AiTaskId.None;
                if (task.Status == AiTaskStatus.Failed)
                {
                    End(slot, TacticOutcome.Failed, context);
                    return;
                }

                if (task.Status != AiTaskStatus.Succeeded)
                {
                    End(slot, TacticOutcome.Expired, context); // cancelled (taken for defence, script): no result
                    return;
                }

                _runs[slot].Step++;
                _runs[slot].StepSince = context.Tick;
                Advance(slot, context);
                return;
            }
        }

        /// <summary>
        /// Starts <paramref name="tactic"/> against the current target whatever its tier, weight or cooldown (a level or a
        /// script: <c>ai:runTactic</c>). False if it is not implemented, already running, no slot is free or it is not possible.
        /// </summary>
        public bool Run(TacticId tactic, in AiContext context)
        {
            ITactic implementation = TacticLibrary.Tactic(tactic);
            if (implementation == null || Find(tactic) >= 0)
            {
                return false;
            }

            BuildFacts(context);
            if (!implementation.IsPossible(_facts))
            {
                return false;
            }

            return Start(implementation, 0, context);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_nextPickTurn);
            hasher.Add(_ownLost);
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                hasher.Add(_used[slot]);
                if (!_used[slot])
                {
                    continue;
                }

                ref readonly TacticRun run = ref _runs[slot];
                hasher.Add((uint)run.Tactic | ((uint)run.Enemy.Raw << 8) | ((uint)run.Step << 16));
                hasher.Add(run.StepSince);
                hasher.Add(run.Started);
                hasher.Add(run.Wave.Value);
                hasher.Add(run.Launched);
                hasher.Add(run.StartPeople);
                hasher.Add(run.StartLost);
            }

            for (int t = 1; t < _cooldownUntil.Length; t++)
            {
                hasher.Add(_cooldownUntil[t]);
                hasher.Add(_weights[t]);
            }

            Stats.AppendTo(ref hasher);
        }

        private void TryStart(in AiContext context)
        {
            int running = Running;
            if (running >= System.Math.Min(MaxRuns, context.Parameters.Get(_ids.MaxTactics)))
            {
                return;
            }

            bool offensive = false;
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot] && (TacticLibrary.Info(_runs[slot].Tactic).Tags & TacticTags.Offensive) != 0)
                {
                    offensive = true;
                }
            }

            int tier = context.Parameters.Get(_ids.TacticTier);
            long total = 0;
            int only = -1;
            int candidates = 0;
            for (int t = 1; t < TacticLibrary.Count; t++)
            {
                _scores[t] = 0;
                var id = (TacticId)t;
                TacticInfo info = TacticLibrary.Info(id);
                ITactic tactic = TacticLibrary.Tactic(id);
                if (tactic == null || info.Tier > tier || (info.Tags & TacticTags.Reaction) != 0
                    || !(info.Serves(_facts.MilitaryGoal) || info.Serves(_facts.EconomicGoal))
                    || context.Tick < _cooldownUntil[t] || Find(id) >= 0 || (offensive && (info.Tags & TacticTags.Offensive) != 0))
                {
                    continue;
                }

                int weight = Weight(id, context);
                if (weight <= 0 || !tactic.IsPossible(_facts))
                {
                    continue;
                }

                long score = (long)tactic.Suitability(_facts) * weight / 100 * Stats.Factor(id, _facts.Target) / 100;
                if (score <= 0)
                {
                    continue;
                }

                _scores[t] = score;
                total += score;
                only = t;
                candidates++;
            }

            if (candidates == 0)
            {
                return;
            }

            int pick = only;
            if (candidates > 1)
            {
                long draw = _ai.Rng.NextInt((int)System.Math.Min(int.MaxValue, total));
                for (int t = 1; t < TacticLibrary.Count; t++)
                {
                    draw -= _scores[t];
                    if (_scores[t] > 0 && draw < 0)
                    {
                        pick = t;
                        break;
                    }
                }
            }

            Start(TacticLibrary.Tactic((TacticId)pick), (int)System.Math.Min(int.MaxValue, _scores[pick]), context);
        }

        private bool Start(ITactic tactic, int score, in AiContext context)
        {
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot])
                {
                    continue;
                }

                _plans[slot].Clear();
                tactic.Plan(_plans[slot]);
                bool waves = false;
                for (int i = 0; i < _plans[slot].Count; i++)
                {
                    waves |= _plans[slot][i].Kind != TacticStepKind.WaitFor && _plans[slot][i].Kind != TacticStepKind.WaitTicks;
                }

                _runs[slot] = new TacticRun
                {
                    Tactic = tactic.Id,
                    Enemy = _facts.Target,
                    StepSince = context.Tick,
                    Started = context.Tick,
                    StartPeople = _facts.Strategy.People,
                    StartLost = _facts.OwnBuildingsLost,
                    Launched = !waves, // a tactic without waves or missions acts from the start
                };
                _used[slot] = true;
                ApplySettings();
                _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)tactic.Id, StartedReason, score, _facts.Target.Raw);
                Advance(slot, context);
                return true;
            }

            return false;
        }

        private void Advance(int slot, in AiContext context)
        {
            ITactic tactic = TacticLibrary.Tactic(_runs[slot].Tactic);
            TacticPlan plan = _plans[slot];
            if (tactic.Fails(_facts, _runs[slot]))
            {
                End(slot, TacticOutcome.Failed, context);
                return;
            }

            while (_runs[slot].Step < plan.Count)
            {
                TacticStep step = plan[_runs[slot].Step];
                long waited = context.Tick - _runs[slot].StepSince;
                bool late = step.Timeout > 0 && waited > context.Clock.Ticks(step.Timeout); // plan durations are authored at 48/s
                switch (step.Kind)
                {
                    case TacticStepKind.Wave:
                        if (!_runs[slot].Wave.IsNone)
                        {
                            if (!context.Tasks.IsLive(_runs[slot].Wave))
                            {
                                End(slot, TacticOutcome.Failed, context); // the wave is gone without a word
                            }

                            return;
                        }

                        if (late || !tactic.IsPossible(_facts))
                        {
                            End(slot, TacticOutcome.Expired, context);
                        }

                        return;
                    case TacticStepKind.Send:
                        if (late || !tactic.IsPossible(_facts))
                        {
                            End(slot, TacticOutcome.Expired, context);
                        }

                        return;
                    case TacticStepKind.Mission:
                        if (!_runs[slot].Wave.IsNone)
                        {
                            if (!context.Tasks.IsLive(_runs[slot].Wave))
                            {
                                End(slot, TacticOutcome.Failed, context); // the mission is gone without a word
                            }

                            return;
                        }

                        if (late || !tactic.IsPossible(_facts))
                        {
                            End(slot, TacticOutcome.Expired, context);
                            return;
                        }

                        if (tactic is ITacticMission mission && mission.StartMission(step.Arg, context, _facts, _runs[slot], out AiTaskId task))
                        {
                            _runs[slot].Wave = task;
                            _runs[slot].Launched = true;
                        }

                        return;
                    case TacticStepKind.WaitFor:
                        if (!tactic.Test(step.Arg, _facts, _runs[slot]))
                        {
                            if (late)
                            {
                                End(slot, TacticOutcome.Expired, context);
                            }

                            return;
                        }

                        break;
                    default:
                        if (waited < context.Clock.Ticks(step.Arg))
                        {
                            return;
                        }

                        break;
                }

                _runs[slot].Step++;
                _runs[slot].StepSince = context.Tick;
            }

            End(slot, TacticOutcome.Succeeded, context);
        }

        private void End(int slot, TacticOutcome outcome, in AiContext context)
        {
            ref TacticRun run = ref _runs[slot];
            TacticInfo info = TacticLibrary.Info(run.Tactic);
            if (run.Launched && outcome != TacticOutcome.Expired)
            {
                int adaptability = AiCharacter.NeutralTrait;
                if (_ai.Character != null)
                {
                    adaptability = _ai.Character.Trait(AiTrait.Adaptability);
                }

                Stats.Record(run.Tactic, run.Enemy, outcome == TacticOutcome.Succeeded,
                    TacticStats.Step(adaptability, context.Parameters.Get(_ids.AdaptRate)));
            }

            long until = long.MaxValue;
            if (!run.Launched)
            {
                // Never ran: may try again soon, or after tacticRetryDelay (a shaman hunt whose shaman stays under a tower was
                // picked ~33 times a game and expired 87 % of the time).
                until = context.Tick + System.Math.Max(context.Clock.Ticks(System.Math.Min(info.CooldownTicks, WaveWaitTicks)),
                    context.Parameters.Get(_ai.MilitaryParameters.TacticRetryDelay));
            }
            else if (run.Tactic == TacticId.Raid)
            {
                until = context.Tick + context.Parameters.Get(_ai.MilitaryParameters.RaidCooldown); // tunable per character, level, script
            }
            else if (info.CooldownTicks != TacticLibrary.Once)
            {
                until = context.Tick + context.Clock.Ticks(info.CooldownTicks);
            }

            _cooldownUntil[(int)run.Tactic] = until;
            _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)run.Tactic, EndedReason, (int)outcome, run.Enemy.Raw);
            _used[slot] = false;
            run = default;
            ApplySettings();
            _nextPickTurn = _ai.Turn; // pick again at the next think
        }

        // Rebuilds the Tactic parameter layer from every running tactic, in slot order.
        private void ApplySettings()
        {
            _ai.Parameters.ClearLayer(AiParameterLayer.Tactic);
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot])
                {
                    TacticLibrary.Tactic(_runs[slot].Tactic).Apply(_ai.Parameters);
                }
            }
        }

        private int Find(TacticId tactic)
        {
            for (int slot = 0; slot < MaxRuns; slot++)
            {
                if (_used[slot] && _runs[slot].Tactic == tactic)
                {
                    return slot;
                }
            }

            return -1;
        }

        private void RefreshListed(AiCharacter character)
        {
            if (_listedBuilt && ReferenceEquals(character, _listedFor))
            {
                return;
            }

            System.Array.Clear(_listed, 0, _listed.Length);
            for (int i = 0; i < character.TacticCount; i++)
            {
                if (TacticLibrary.TryParse(character.TacticAt(i), out TacticId id))
                {
                    _listed[(int)id] = true;
                }
            }

            _listedFor = character;
            _listedBuilt = true;
        }

        private void BuildFacts(in AiContext context)
        {
            StrategyState state = _ai.StrategyState;
            var facts = new TacticFacts
            {
                Tick = context.Tick, Clock = context.Clock, MilitaryGoal = -1, EconomicGoal = -1, Target = state.Target,
                RaidStartAfter = context.Parameters.Get(_ai.MilitaryParameters.RaidStartAfter),
            };
            if (_ai.Ports.Strategist is ITargetChooser strategist)
            {
                facts.Strategy = strategist.Facts;
            }

            if (state.HasMilitaryGoal)
            {
                facts.MilitaryGoal = (int)state.MilitaryGoal;
            }

            if (state.HasEconomicGoal)
            {
                facts.EconomicGoal = (int)state.EconomicGoal;
            }

            facts.TargetIsAttacker = !state.Target.IsNeutral && state.Target == state.Attacker;
            facts.NeedsPeople = _ai.Ports.Economy == null || _ai.Ports.Economy.NeedsPeople;
            IWorldView view = context.View;
            int braves = 0;
            for (int u = 0; u < view.Definitions.UnitCount; u++)
            {
                UnitRole role = view.Definitions.Unit(DefinitionIndex.FromInt(u)).Role;
                if (role == UnitRole.Warrior)
                {
                    facts.Warriors += _ai.Knowledge.CountOwn(u);
                }
                else if (role == UnitRole.Brave)
                {
                    braves += _ai.Knowledge.CountOwn(u);
                }
                else if (role == UnitRole.Firewarrior)
                {
                    facts.Firewarriors += _ai.Knowledge.IdleOwn(u); // idle: the ones a wave can take
                }
                else if (role == UnitRole.Spy)
                {
                    facts.Spies += _ai.Knowledge.IdleOwn(u); // idle: the ones a mission can take
                }
                else if (role == UnitRole.Preacher)
                {
                    facts.Preachers += _ai.Knowledge.IdleOwn(u);
                }
            }

            facts.OwnBuildingsLost = _ownLost;
            for (int b = 0; b < view.Definitions.BuildingCount && !facts.CanTower; b++)
            {
                Simulation.Definitions.BuildingStats tower = view.Definitions.Building(DefinitionIndex.FromInt(b));
                facts.CanTower = tower.Has(BuildingRoles.Garrison) && !tower.Has(BuildingRoles.Housing) && !tower.Has(BuildingRoles.Training)
                    && _ai.Capabilities.Building(b) != Obtainability.Cannot;
            }

            facts.SpareBraves = System.Math.Max(0, braves - context.Parameters.Get(_ai.OperationsParameters.MinBraves));
            if (!state.Target.IsNeutral)
            {
                var units = new KnownEnemyCursor(_ai.Knowledge, view, state.Target, EntityKind.Unit);
                while (units.MoveNext())
                {
                    UnitRole role = view.Definitions.Unit(DefinitionIndex.FromInt(units.Current.Definition)).Role;
                    if (role != UnitRole.Brave && role != UnitRole.Shaman)
                    {
                        facts.TargetSoldiers++;
                    }

                    facts.TargetShamanKnown |= role == UnitRole.Shaman;
                }

                var buildings = new KnownEnemyCursor(_ai.Knowledge, view, state.Target, EntityKind.Building);
                while (buildings.MoveNext())
                {
                    Simulation.Definitions.BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(buildings.Current.Definition));
                    if (stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training))
                    {
                        facts.TargetTowers++;
                    }
                }
            }

            if (!_ai.Knowledge.Own.Shaman.IsNone)
            {
                for (int s = 0; s < _ai.Shared.Content.SpellCount; s++)
                {
                    if (_ai.Capabilities.Charges(s) <= 0)
                    {
                        continue;
                    }

                    AiTraits spell = _ai.Shared.Content.Spell(s);
                    facts.AttackCharge |= (spell.Roles & (AiRoles.AreaDamage | AiRoles.Military)) != 0;
                    facts.OpenerCharge |= spell.SpellRole == AiSpellRole.Opener;
                    facts.ReleaseCharge |= spell.SpellRole == AiSpellRole.Release;
                    facts.HypnoCharge |= spell.Effect.Takes > 0;
                }
            }

            for (int v = 0; v < _ai.Shared.Content.VehicleCount && !facts.CanTransport; v++)
            {
                facts.CanTransport = _ai.Capabilities.Vehicle(v) != Obtainability.Cannot;
            }

            if (_ai.Ports.Fleet is IFleetPlanner transport)
            {
                facts.CanBalloon = transport.Readiness(context, AttackMode.Balloon, true, out _);
            }

            if (_ai.Ports.Terrain is ITerrainPlanner terrain && _ai.Ports.Spells is ISpellPlanner spells)
            {
                facts.CanBridge = terrain.BridgeSpell(context, spells) >= 0;
                facts.CanCut = terrain.CanUse(TerrainUse.Cut, context, spells);
                facts.CanSwamp = terrain.CanUse(TerrainUse.Swamp, context, spells);
            }

            for (int u = 0; u < view.Definitions.UnitCount && !facts.CanPreach; u++)
            {
                facts.CanPreach = view.Definitions.Unit(DefinitionIndex.FromInt(u)).Role == UnitRole.Preacher
                    && _ai.Capabilities.Unit(u) != Obtainability.Cannot;
            }

            if (!state.Target.IsNeutral && _ai.Base.HasCentre)
            {
                EnemyEstimate estimate = _ai.Knowledge.Estimate(state.Target, context.Tick, view.Map.Metrics);
                facts.FootRoute = estimate.HasBase && context.Map.Reachable(view, HomeLand.Point(context, _ai.Base), estimate.BaseCentre, MoveDomain.Foot);
            }

            _facts = facts;
        }

        private sealed class TacticsFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new TacticsModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_runs.Length);
            for (int i = 0; i < _runs.Length; i++)
            {
                _runs[i].WriteState(writer);
            }

            writer.AddArray(_used);
            writer.Add(_plans.Length);
            for (int i = 0; i < _plans.Length; i++)
            {
                _plans[i].WriteState(writer);
            }

            writer.AddArray(_cooldownUntil);
            writer.AddArray(_weights);
            writer.AddArray(_listed);
            writer.AddArray(_scores);
            writer.AddArray(_makesWaves);
            writer.Add(_listedFor != null && ReferenceEquals(_listedFor, _ai.Character)); // _listedFor is the cache key of _listed
            writer.Add(_listedBuilt);
            writer.Add(_nextPickTurn);
            writer.Add(_ownLost);
            _facts.WriteState(writer);
            Stats.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ExpectCount(_runs.Length);
            for (int i = 0; i < _runs.Length; i++)
            {
                _runs[i].ReadState(reader);
            }

            reader.ReadArray(_used.AsSpan());
            reader.ExpectCount(_plans.Length);
            for (int i = 0; i < _plans.Length; i++)
            {
                _plans[i].ReadState(reader);
            }

            reader.ReadArray(_cooldownUntil.AsSpan());
            reader.ReadArray(_weights.AsSpan());
            reader.ReadArray(_listed.AsSpan());
            reader.ReadArray(_scores.AsSpan());
            reader.ReadArray(_makesWaves.AsSpan());
            _listedFor = reader.ReadBool() ? _ai.Character : null; // a different key only rebuilds _listed, with the same result
            _listedBuilt = reader.ReadBool();
            _nextPickTurn = reader.ReadLong();
            _ownLost = reader.ReadInt();
            _facts.ReadState(reader);
            Stats.ReadState(reader);
        }
    }
}
