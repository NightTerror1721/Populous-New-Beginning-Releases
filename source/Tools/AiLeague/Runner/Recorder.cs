// Recorder: watches a headless AI match tick by tick and writes compact machine-readable tables.
// Files (outDir): meta.json, tribes.json, timeline.csv, events.csv, tasks.csv, squads.csv, defence.csv, counters.csv, ai.csv
// Read-only: it never changes the match (hashes must equal an unrecorded run; AiTrace.Enabled only fills the ring).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.AI;
using Populous.AI.Claims;
using Populous.AI.Operations;
using Populous.AI.Roster;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Spells;
using Populous.Simulation.Vehicles;

sealed class Recorder
{
    const int Tps = TickRate.DefaultTicksPerSecond;
    const int EpisodeQuietTicks = 30 * Tps;  // a defence episode ends after 30 s without enemy damage near the base
    const int EpisodeMarginCells = 4;         // damage within DefenceRadius + 4 cells of the base centre counts

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    readonly Match _match;
    readonly IWorldView _view;
    readonly AiSystem _ai;
    readonly string _dir;
    readonly int _sampleTicks;
    readonly int _cells;
    readonly string[] _unitIds, _buildingIds, _vehicleIds, _spellIds;
    readonly T[] _t;                               // by AI index
    readonly Dictionary<int, int> _byRaw = new Dictionary<int, int>(); // tribe raw -> AI index
    readonly Dictionary<long, int> _originToAi = new Dictionary<long, int>();
    readonly StreamWriter _timeline, _events, _tasks, _squads, _defence, _aiLog;
    readonly Dictionary<string, long> _counters = new Dictionary<string, long>();
    long _tick;

    public bool Finished { get; private set; }

    sealed class TaskInfo { public int Kind, Class, Origin; public long Created = -1, Started = -1; }

    sealed class SquadInfo
    {
        public uint Task; public int Role, Enemy, Mode, Start; public bool Shaman, Opener; public int OpenerCasts;
        public int OwnDeaths, EnemyDeaths, Razed; public int[] Launch; public int MaxMembers, MembersMove = -1, MembersEngage = -1, MembersLast; public long First, Last; public long[] StateAt = new long[16]; public int LastState = -1;
    }

    sealed class Episode { public long Start, LastHit; public int Attacker, Hits, OwnDeaths, EnemyDeaths, BuildingsLost; public long Response = -1; public int ResponseKind; }

    sealed class T
    {
        public TribeAi Ai; public int Raw; public long TraceLast;
        public long Pop25 = -1, Pop50 = -1, Pop100 = -1, Peak, PeakTick, ElimTick = -1, WonTick = -1;
        public long FirstWave = -1, FirstLaunch = -1, FirstArrive = -1, FirstVehicle = -1, FirstCast = -1;
        public Dictionary<string, long> FirstUnit = new Dictionary<string, long>();
        public Dictionary<string, long> FirstBuilding = new Dictionary<string, long>();
        public Dictionary<string, int> Casts = new Dictionary<string, int>();
        public long BraveSamples, IdleSamples, LastTaskAdded, IdleSince, LongestNoTask;
        public int Born, Trained, Deaths, Kills, Converted, LostToConvert, BuildingsDone, BuildingsLost, BuildingsRazed;
        public int VehiclesMade, Boarded, Waves, Wins;
        public long ManaSpentSamples;
        public Dictionary<uint, TaskInfo> Tasks = new Dictionary<uint, TaskInfo>();
        public Dictionary<uint, SquadInfo> Squads = new Dictionary<uint, SquadInfo>();
        public Episode Ep; public int Episodes; public int BornAtLastSample; public long FinishableTicks; public HashSet<int> FinishableEnemies = new HashSet<int>();
    }

    public Recorder(Match match, AiSystem ai, string dir, int sampleSeconds)
    {
        _match = match;
        _view = match.View;
        _ai = ai;
        _dir = dir;
        _sampleTicks = Math.Max(1, sampleSeconds) * Tps;
        _cells = _view.Map.Metrics.CellsPerSide;
        var src = _view.Definitions.Source;
        _unitIds = new string[src.Units.Count];
        for (int i = 0; i < _unitIds.Length; i++) _unitIds[i] = src.Units[i].Id;
        _buildingIds = new string[src.Buildings.Count];
        for (int i = 0; i < _buildingIds.Length; i++) _buildingIds[i] = src.Buildings[i].Id;
        _vehicleIds = new string[src.Vehicles.Count];
        for (int i = 0; i < _vehicleIds.Length; i++) _vehicleIds[i] = src.Vehicles[i].Id;
        _spellIds = new string[Math.Max(_view.Spells.SpellCount, 1)];
        for (int i = 0; i < src.Spells.Count; i++)
        {
            int idx = _view.Spells.IndexOf(src.Spells[i].Id);
            if (idx >= 0 && idx < _spellIds.Length) _spellIds[idx] = src.Spells[i].Id;
        }

        _t = new T[ai.Count];
        for (int i = 0; i < ai.Count; i++)
        {
            var tribe = ai.At(i);
            tribe.Trace.Enabled = true;
            _t[i] = new T { Ai = tribe, Raw = tribe.Tribe.Raw, TraceLast = tribe.Trace.Recorded };
            _byRaw[tribe.Tribe.Raw] = i;
            _originToAi[OriginKey(tribe.Orders.Origin)] = i;
        }

        _timeline = W("timeline.csv");
        var h = new StringBuilder("tick,min,tribe,people,max_pop,housing,mana,held_mana,charges,idle_braves,tasks_live,squads,orders_sent,orders_dropped,build_radius,defence_radius,shaman_deaths,waves,born_interval,huts_active,hut_occupants,braves_housed");
        foreach (var u in _unitIds) h.Append(",u_").Append(u);
        foreach (var b in _buildingIds) h.Append(",b_").Append(b);
        foreach (var b in _buildingIds) h.Append(",bu_").Append(b);
        foreach (var v in _vehicleIds) h.Append(",v_").Append(v);
        _timeline.WriteLine(h.ToString());
        _events = W("events.csv");
        _events.WriteLine("tick,event,tribe,other,what,x");
        _tasks = W("tasks.csv");
        _tasks.WriteLine("tribe,task,kind,class,origin,created,started,ended,status,fail,wait_s,run_s");
        _squads = W("squads.csv");
        _squads.WriteLine("tribe,task,role,enemy,mode,strength,max_members,members_move,members_engage,members_last,with_shaman,has_opener,opener_casts,first,last,last_state,t_gather,t_move,t_regroup,t_engage,t_retreat,t_done,t_hold,t_embark,t_ride,status,fail,own_deaths,enemy_deaths,razed,launch_soldiers,launch_free,launch_inside,launch_posts,launch_defend,launch_other_task,launch_preachers");
        _defence = W("defence.csv");
        _defence.WriteLine("tribe,attacker,start,end,dur_s,hits,response_s,response_kind,own_deaths,enemy_deaths,buildings_lost");
        _aiLog = W("ai.csv");
        _aiLog.WriteLine("tick,tribe,module,kind,subject,reason,a,b");
    }

    StreamWriter W(string name) => new StreamWriter(Path.Combine(_dir, name), false, new UTF8Encoding(false), 1 << 16);

    static long OriginKey(object origin) => origin.GetHashCode() ^ ((long)origin.ToString().GetHashCode() << 32);

    void Count(string key, long n = 1)
    {
        _counters.TryGetValue(key, out long v);
        _counters[key] = v + n;
    }

    int AiOf(int raw) => _byRaw.TryGetValue(raw, out int i) ? i : -1;

    public void OnTick()
    {
        _tick = _view.Tick;
        DrainTraces();
        ScanTasksAndSquads();
        ReadEvents();
        if (_tick % Tps == 0) SampleSecond();
        if (_tick % _sampleTicks == 0) WriteTimeline();
        CloseQuietEpisodes(false);
    }

    // ---------- AI trace ----------
    void DrainTraces()
    {
        for (int i = 0; i < _t.Length; i++)
        {
            var t = _t[i];
            long recorded = t.Ai.Trace.Recorded;
            int fresh = (int)Math.Min(recorded - t.TraceLast, AiTrace.Capacity);
            t.TraceLast = recorded;
            for (int age = fresh - 1; age >= 0; age--) OnTrace(i, t.Ai.Trace.Newest(age));
        }
    }

    void OnTrace(int i, AiTraceEntry e)
    {
        var t = _t[i];
        bool log = e.Kind != AiTraceKind.TaskCreated && e.Kind != AiTraceKind.TaskEnded; // tasks go to tasks.csv
        if (log)
        {
            _aiLog.WriteLine(string.Join(",", e.Tick.ToString(Inv), t.Raw, e.Module.Value, e.Kind.ToString(), e.Subject, e.Reason, e.A, e.B));
        }

        switch (e.Kind)
        {
            case AiTraceKind.TaskCreated:
                if (!t.Tasks.TryGetValue(e.Subject, out var info)) t.Tasks[e.Subject] = info = new TaskInfo();
                info.Kind = e.A; info.Class = e.B; info.Origin = e.Module.Value; info.Created = e.Tick;
                Count("task_created." + (AiTaskKind)e.A);
                if (t.Ep != null && t.Ep.Response < 0 && IsDefenceKind((AiTaskKind)e.A))
                {
                    t.Ep.Response = e.Tick; t.Ep.ResponseKind = e.A;
                }
                break;
            case AiTraceKind.TaskRefused:
                Count("task_refused." + (AiTaskKind)e.A + ".t" + t.Raw);
                break;
            case AiTraceKind.TaskEnded:
                EndTask(t, e.Subject, e.Tick, e.A, e.B);
                break;
            case AiTraceKind.OrderRefused:
                Count("ai_order_refused.r" + e.A);
                break;
            case AiTraceKind.Decision:
                if (e.Module == AiModuleId.Military && e.Reason == MilitaryModule.WavePlannedReason)
                {
                    t.Waves++;
                    if (t.FirstWave < 0) t.FirstWave = e.Tick;
                    _events.WriteLine(string.Join(",", e.Tick, "wave_planned", t.Raw, e.B, e.A, e.Subject));
                }
                break;
        }
    }

    static bool IsDefenceKind(AiTaskKind k) =>
        k == AiTaskKind.Defend || k == AiTaskKind.DefendShaman || k == AiTaskKind.PopulateTower || k == AiTaskKind.Scatter
        || k == AiTaskKind.Shelter || k == AiTaskKind.Guard;

    void EndTask(T t, uint id, long tick, int status, int fail)
    {
        t.Tasks.TryGetValue(id, out var info);
        info ??= new TaskInfo { Created = tick, Kind = 0 };
        long started = info.Started >= 0 ? info.Started : -1;
        double wait = ((started >= 0 ? started : tick) - info.Created) / (double)Tps;
        double run = started >= 0 ? (tick - started) / (double)Tps : 0;
        _tasks.WriteLine(string.Join(",", t.Raw, id, (AiTaskKind)info.Kind, (AiPriorityClass)info.Class, info.Origin, info.Created, started, tick,
            (AiTaskStatus)status, (AiFailReason)fail, wait.ToString("F1", Inv), run.ToString("F1", Inv)));
        t.Tasks.Remove(id);
        if (t.Squads.TryGetValue(id, out var sq))
        {
            WriteSquad(t, sq, (AiTaskStatus)status, (AiFailReason)fail);
            t.Squads.Remove(id);
        }
    }

    // ---------- tasks and squads (state the trace does not carry) ----------
    void ScanTasksAndSquads()
    {
        for (int i = 0; i < _t.Length; i++)
        {
            var t = _t[i];
            var store = t.Ai.Tasks;
            for (int s = 0; s < store.Capacity; s++)
            {
                if (!store.IsUsed(s)) continue;
                ref AiTask task = ref store.At(s);
                if (!t.Tasks.TryGetValue(task.Id.Value, out var info))
                {
                    t.Tasks[task.Id.Value] = info = new TaskInfo { Kind = (int)task.Kind, Class = (int)task.Class, Created = _tick };
                }

                if (info.Started < 0 && task.Status == AiTaskStatus.Running) info.Started = _tick;
            }

            var squads = t.Ai.Squads;
            for (int s = 0; s < SquadStore.Capacity; s++)
            {
                if (!squads.IsUsed(s)) continue;
                ref Squad q = ref squads.At(s);
                if (!t.Squads.TryGetValue(q.Task.Value, out var sq))
                {
                    t.Squads[q.Task.Value] = sq = new SquadInfo
                    {
                        Task = q.Task.Value, Role = (int)q.Role, Enemy = q.Enemy.Raw, Mode = (int)q.Mode, Start = (int)q.StartStrength,
                        Shaman = q.WithShaman, Opener = q.HasOpener, First = _tick,
                    };
                    for (int k = 0; k < sq.StateAt.Length; k++) sq.StateAt[k] = -1;
                }

                sq.Last = _tick;
                sq.Enemy = q.Enemy.Raw;
                sq.Start = Math.Max(sq.Start, (int)q.StartStrength);
                sq.OpenerCasts = Math.Max(sq.OpenerCasts, q.OpenerCasts);
                int st = (int)q.State;
                if (st != sq.LastState || _tick % Tps == 0)
                {
                    int members = t.Ai.Claims.CountOf(ClaimOwner.ForTask(q.Task));
                    sq.MembersLast = members;
                    sq.MaxMembers = Math.Max(sq.MaxMembers, members);
                    if (q.State == SquadState.Move && sq.MembersMove < 0) sq.MembersMove = members;
                    if (q.State == SquadState.Engage && sq.MembersEngage < 0) sq.MembersEngage = members;
                }

                if (st != sq.LastState)
                {
                    if (st < sq.StateAt.Length && sq.StateAt[st] < 0) sq.StateAt[st] = _tick;
                    sq.LastState = st;
                    if (q.State == SquadState.Move && t.FirstLaunch < 0) t.FirstLaunch = _tick;
                    if (q.State == SquadState.Move && sq.Launch == null) sq.Launch = SoldierSplit(t);
                    if (q.State == SquadState.Engage && t.FirstArrive < 0) t.FirstArrive = _tick;
                }
            }
        }
    }

    // Soldiers (warriors + firewarriors) of the tribe when a wave leaves: total, free outside, inside buildings, held by
    // posts (Guard/Patrol/PopulateTower), by defence (Defend/DefendShaman), by other tasks; plus preachers.
    int[] SoldierSplit(T t)
    {
        var r = new int[7];
        var units = t.Ai.Units;
        for (int u = 0; u < units.Count; u++)
        {
            ref readonly var unit = ref units.At(u);
            if (unit.Role == UnitRole.Preacher) { r[6]++; continue; }
            if (unit.Role != UnitRole.Warrior && unit.Role != UnitRole.Firewarrior) continue;
            r[0]++;
            var owner = t.Ai.Claims.OwnerOf(unit.Id);
            if (owner.IsNone || owner.IsScript || !t.Ai.Tasks.IsLive(owner.Task))
            {
                if (unit.Place == OwnUnitPlace.Housed) r[2]++; else r[1]++;
                continue;
            }

            var kind = t.Ai.Tasks.Get(owner.Task).Kind;
            if (kind == AiTaskKind.Guard || kind == AiTaskKind.Patrol || kind == AiTaskKind.PopulateTower) r[3]++;
            else if (kind == AiTaskKind.Defend || kind == AiTaskKind.DefendShaman) r[4]++;
            else r[5]++;
        }

        return r;
    }

    // The squad of tribe index i that unit raw belongs to (by its claim), or null.
    SquadInfo SquadOf(int i, long raw)
    {
        if (i < 0 || !EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id)) return null;
        var owner = _t[i].Ai.Claims.OwnerOf(id);
        if (owner.IsNone || owner.IsScript) return null;
        return _t[i].Squads.TryGetValue(owner.Task.Value, out var sq) ? sq : null;
    }

    readonly Dictionary<long, long> _lastStriker = new Dictionary<long, long>();

    void WriteSquad(T t, SquadInfo sq, AiTaskStatus status, AiFailReason fail)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(",", t.Raw, sq.Task, (SquadRole)sq.Role, sq.Enemy, (AttackMode)sq.Mode, sq.Start, sq.MaxMembers, sq.MembersMove, sq.MembersEngage, sq.MembersLast, sq.Shaman ? 1 : 0, sq.Opener ? 1 : 0,
            sq.OpenerCasts, sq.First, sq.Last, sq.LastState >= 0 ? ((SquadState)sq.LastState).ToString() : ""));
        for (int k = 0; k <= 8; k++) sb.Append(',').Append(sq.StateAt[k]);
        sb.Append(',').Append(status).Append(',').Append(fail);
        sb.Append(',').Append(sq.OwnDeaths).Append(',').Append(sq.EnemyDeaths).Append(',').Append(sq.Razed);
        for (int k = 0; k < 7; k++) sb.Append(',').Append(sq.Launch != null ? sq.Launch[k] : -1);
        _squads.WriteLine(sb.ToString());
    }

    // ---------- simulation events ----------
    bool TryUnit(long raw, out UnitData data)
    {
        data = default;
        if (!EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id) || id.Kind != EntityKind.Unit) return false;
        var pool = _view.Entities.Units;
        if (!pool.TryRead(id, out int slot)) return false;
        data = pool.Read(slot);
        return true;
    }

    bool TryBuilding(long raw, out BuildingData data)
    {
        data = default;
        if (!EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id) || id.Kind != EntityKind.Building) return false;
        var pool = _view.Entities.Buildings;
        if (!pool.TryRead(id, out int slot)) return false;
        data = pool.Read(slot);
        return true;
    }

    bool IsHut(int b) => b >= 0 && b < _buildingIds.Length && _buildingIds[b].StartsWith("hut", StringComparison.Ordinal);

    string U(DefinitionIndex d) => d.Value >= 0 && d.Value < _unitIds.Length ? _unitIds[d.Value] : "u" + d.Value;
    string B(DefinitionIndex d) => d.Value >= 0 && d.Value < _buildingIds.Length ? _buildingIds[d.Value] : "b" + d.Value;

    void Ev(string name, int tribe, int other, string what, long x = 0) =>
        _events.WriteLine(string.Join(",", _tick.ToString(Inv), name, tribe, other, what, x.ToString(Inv)));

    void ReadEvents()
    {
        var span = _match.Events.Events;
        for (int n = 0; n < span.Length; n++)
        {
            ref readonly SimEvent e = ref span[n];
            var k = e.Kind;
            if (k == EffectEvents.UnitDamaged) OnDamaged(e);
            else if (k == EffectEvents.UnitDied) OnDied(e);
            else if (k == SimEventKinds.UnitBorn)
            {
                if (TryUnit(e.A, out var u)) { int i = AiOf(u.Owner.Raw); if (i >= 0) _t[i].Born++; Count("born.t" + u.Owner.Raw); }
            }
            else if (k == CombatEvents.UnitTrained)
            {
                if (TryUnit(e.A, out var u))
                {
                    string type = U(u.Definition);
                    int i = AiOf(u.Owner.Raw);
                    if (i >= 0) { _t[i].Trained++; if (!_t[i].FirstUnit.ContainsKey(type)) _t[i].FirstUnit[type] = _tick; }
                    Ev("trained", u.Owner.Raw, 0, type);
                }
            }
            else if (k == SimEventKinds.BuildingCompleted)
            {
                if (TryBuilding(e.A, out var b))
                {
                    string type = B(b.Definition);
                    int i = AiOf(b.Owner.Raw);
                    if (i >= 0) { _t[i].BuildingsDone++; if (!_t[i].FirstBuilding.ContainsKey(type)) _t[i].FirstBuilding[type] = _tick; }
                    Ev("building_done", b.Owner.Raw, 0, type);
                }
            }
            else if (k == SimEventKinds.BuildingDestroyed)
            {
                var d = BuildingDestroyedEvent.Read(e);
                int byTribe = 0;
                if (!d.By.IsNone && TryUnit(unchecked((long)d.By.Raw), out var killer)) byTribe = killer.Owner.Raw;
                else if (d.Cause == CollapseCause.Damage || d.Cause == CollapseCause.Explode) byTribe = EnemyNear(d.Anchor, d.Owner.Raw);
                int i = AiOf(d.Owner.Raw);
                if (i >= 0) { _t[i].BuildingsLost++; if (_t[i].Ep != null) _t[i].Ep.BuildingsLost++; }
                int j = AiOf(byTribe);
                if (j >= 0 && byTribe != d.Owner.Raw)
                {
                    _t[j].BuildingsRazed++;
                    var sq = SquadOf(j, unchecked((long)d.By.Raw)) ?? OnlyEngagedSquad(j, d.Owner.Raw);
                    if (sq != null) sq.Razed++;
                }
                Ev("building_lost", d.Owner.Raw, byTribe, B(d.Definition), (long)d.Cause);
            }
            else if (k == Casting.Cast)
            {
                int raw = (int)e.A;
                string spell = e.B >= 0 && e.B < _spellIds.Length && _spellIds[e.B] != null ? _spellIds[e.B] : "s" + e.B;
                int i = AiOf(raw);
                if (i >= 0)
                {
                    _t[i].Casts.TryGetValue(spell, out int c);
                    _t[i].Casts[spell] = c + 1;
                    if (_t[i].FirstCast < 0) _t[i].FirstCast = _tick;
                }

                Ev("cast", raw, 0, spell);
            }
            else if (k == EffectEvents.UnitConverted)
            {
                int from = (int)e.B, to = (int)e.C;
                int i = AiOf(to); if (i >= 0) _t[i].Converted++;
                int j = AiOf(from); if (j >= 0) _t[j].LostToConvert++;
                Count("converted.from" + from + ".to" + to);
            }
            else if (k == VehicleEvents.Made)
            {
                int raw = (int)e.C; int i = AiOf(raw);
                if (i >= 0) { _t[i].VehiclesMade++; if (_t[i].FirstVehicle < 0) _t[i].FirstVehicle = _tick; }
                Ev("vehicle_made", raw, 0, "");
            }
            else if (k == VehicleEvents.Boarded)
            {
                if (TryUnit(e.B, out var u)) { int i = AiOf(u.Owner.Raw); if (i >= 0) _t[i].Boarded++; Count("boarded.t" + u.Owner.Raw); }
            }
            else if (k == VehicleEvents.Left) Count("vehicle_left" + (e.C == 1 ? "_forced" : ""));
            else if (k == VehicleEvents.Destroyed) { Ev("vehicle_destroyed", (int)e.B, 0, e.C == 1 ? "blown" : "sunk"); }
            else if (k == CombatEvents.TribeDefeated)
            {
                int i = AiOf((int)e.A); if (i >= 0 && _t[i].ElimTick < 0) _t[i].ElimTick = _tick;
                Ev("tribe_defeated", (int)e.A, 0, "");
            }
            else if (k == CombatEvents.TribeWon)
            {
                int i = AiOf((int)e.A); if (i >= 0) _t[i].WonTick = _tick;
                Ev("tribe_won", (int)e.A, 0, "");
                Finished = true;
            }
            else if (k == CombatEvents.FightStarted) Count("fights");
            else if (k == CombatEvents.FightStrike) _lastStriker[e.B] = e.A;
            else if (k == SimEventKinds.CommandRejected)
            {
                var origin = CommandRejectedEvent.ReadOrigin(e);
                int i = _originToAi.TryGetValue(OriginKey(origin), out int ai) ? ai : -1;
                Count("cmd_rejected." + CommandRejectedEvent.ReadReason(e) + (i >= 0 ? ".t" + _t[i].Raw : ".other"));
            }
            else if (k == SimEventKinds.MoverFailed)
            {
                if (TryUnit(e.A, out var u)) Count("mover_failed.t" + u.Owner.Raw);
            }
            else if (k == SimEventKinds.WoodNotFound)
            {
                if (TryUnit(e.A, out var u)) Count("wood_not_found.t" + u.Owner.Raw);
            }
            else if (k == SimEventKinds.BuildingRefused) Count("building_refused");
            else if (k == SimEventKinds.OrderRefused) Count("order_refused");
            else if (k == CombatEvents.ShamanImprisoned) Count("shaman_imprisoned");
        }
    }

    void OnDied(in SimEvent e)
    {
        int killer = (int)e.C;
        if (!TryUnit(e.A, out var u)) return;
        int victim = u.Owner.Raw;
        string type = U(u.Definition);
        int i = AiOf(victim);
        if (i >= 0) { _t[i].Deaths++; if (_t[i].Ep != null) _t[i].Ep.OwnDeaths++; }
        var own = SquadOf(i, e.A);
        if (own != null) own.OwnDeaths++;
        int j = AiOf(killer);
        if (j >= 0 && killer != victim)
        {
            SquadInfo by = _lastStriker.TryGetValue(e.A, out long striker) ? SquadOf(j, striker) : null;
            if (by == null) by = OnlyEngagedSquad(j, victim);
            if (by != null) by.EnemyDeaths++;
            _t[j].Kills++;
            if (_t[j].Ep != null && _t[j].Ep.Attacker == victim) _t[j].Ep.EnemyDeaths++;
        }

        _lastStriker.Remove(e.A);
        Ev("died", victim, killer, type, e.B);
    }

    // The simulation does not say who destroyed a building (BuildingDestroyedEvent.By is always None): credit the tribe with
    // the most living units within RazeCells of its anchor, other than the owner (0 = nobody near: spells, fire, wild).
    const int RazeCells = 8;

    int EnemyNear(CellCoord anchor, int owner)
    {
        var per = new int[TribeId.MaxTribes + 1];
        var units = _view.Entities.Units;
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly var u = ref units.Read(s);
            int raw = u.Owner.Raw;
            if (raw == 0 || raw == owner || raw > TribeId.MaxTribes || u.DeathPlusOne != 0) continue;
            int dx = Wrap((u.Transform.Position.RawX >> MapMetrics.SubUnitsPerCellShift) - anchor.X);
            int dz = Wrap((u.Transform.Position.RawZ >> MapMetrics.SubUnitsPerCellShift) - anchor.Z);
            if (dx * dx + dz * dz <= RazeCells * RazeCells) per[raw]++;
        }

        int best = 0;
        for (int r = 1; r < per.Length; r++) if (per[r] > per[best]) best = r;
        return per[best] > 0 ? best : 0;
    }

    SquadInfo OnlyEngagedSquad(int j, int enemy)
    {
        SquadInfo found = null;
        foreach (var sq in _t[j].Squads.Values)
        {
            if (sq.Enemy != enemy || sq.LastState != (int)SquadState.Engage) continue;
            if (found != null) return null;
            found = sq;
        }

        return found;
    }

    void OnDamaged(in SimEvent e)
    {
        int source = (int)e.C;
        if (!TryUnit(e.A, out var u)) return;
        int victim = u.Owner.Raw;
        if (source == 0 || source == victim) return;
        int i = AiOf(victim);
        if (i < 0) return;
        var t = _t[i];
        var layout = t.Ai.Base;
        if (!layout.HasCentre) return;
        int rawX = (int)((ulong)e.D >> 32);
        int rawZ = (int)(uint)e.D;
        int cx = rawX >> MapMetrics.SubUnitsPerCellShift, cz = rawZ >> MapMetrics.SubUnitsPerCellShift;
        int bx = layout.Centre.RawX >> MapMetrics.SubUnitsPerCellShift, bz = layout.Centre.RawZ >> MapMetrics.SubUnitsPerCellShift;
        int dx = Wrap(cx - bx), dz = Wrap(cz - bz);
        int r = layout.DefenceRadius + EpisodeMarginCells;
        if (dx * dx + dz * dz > r * r) { Count("hits_away"); return; }
        Count("hits_near_base");
        if (t.Ep != null && _tick - t.Ep.LastHit > EpisodeQuietTicks) CloseEpisode(t);
        if (t.Ep == null) { t.Ep = new Episode { Start = _tick, Attacker = source }; t.Episodes++; }
        t.Ep.LastHit = _tick;
        t.Ep.Hits++;
    }

    int Wrap(int d)
    {
        d %= _cells;
        if (d > _cells / 2) d -= _cells;
        if (d < -_cells / 2) d += _cells;
        return d;
    }

    void CloseQuietEpisodes(bool all)
    {
        for (int i = 0; i < _t.Length; i++)
            if (_t[i].Ep != null && (all || _tick - _t[i].Ep.LastHit > EpisodeQuietTicks)) CloseEpisode(_t[i]);
    }

    void CloseEpisode(T t)
    {
        var ep = t.Ep;
        t.Ep = null;
        _defence.WriteLine(string.Join(",", t.Raw, ep.Attacker, ep.Start, ep.LastHit, ((ep.LastHit - ep.Start) / (double)Tps).ToString("F1", Inv), ep.Hits,
            ep.Response >= 0 ? ((ep.Response - ep.Start) / (double)Tps).ToString("F1", Inv) : "", ep.Response >= 0 ? ((AiTaskKind)ep.ResponseKind).ToString() : "",
            ep.OwnDeaths, ep.EnemyDeaths, ep.BuildingsLost));
    }

    // ---------- samples ----------
    void SampleSecond()
    {
        int alive = 0;
        for (int i = 0; i < _t.Length; i++)
        {
            var t = _t[i];
            var tribe = TribeId.FromRaw(t.Raw);
            ref readonly var eco = ref _view.Tribes[tribe];
            int people = eco.People;
            if (people > 0) alive++;
            if (people > t.Peak) { t.Peak = people; t.PeakTick = _tick; }
            if (people >= 25 && t.Pop25 < 0) t.Pop25 = _tick;
            if (people >= 50 && t.Pop50 < 0) t.Pop50 = _tick;
            if (people >= 100 && t.Pop100 < 0) t.Pop100 = _tick;
            if (people == 0 && eco.HadPeople && t.ElimTick < 0) t.ElimTick = _tick;
            var units = t.Ai.Units;
            for (int u = 0; u < units.Count; u++)
            {
                ref readonly var unit = ref units.At(u);
                if (unit.Role != UnitRole.Brave) continue;
                t.BraveSamples++;
                if (unit.IsIdleOutside) t.IdleSamples++;
            }

            long added = t.Ai.Tasks.Added;
            if (added != t.LastTaskAdded || people == 0) t.IdleSince = _tick;
            t.LastTaskAdded = added;
            t.LongestNoTask = Math.Max(t.LongestNoTask, _tick - t.IdleSince);
        }

        for (int i = 0; i < _t.Length; i++)
        {
            int mine = _view.Tribes[TribeId.FromRaw(_t[i].Raw)].People;
            bool any = false;
            for (int j = 0; j < _t.Length; j++)
            {
                if (j == i) continue;
                int theirs = _view.Tribes[TribeId.FromRaw(_t[j].Raw)].People;
                if (theirs > 0 && theirs < 25 && mine > 2 * theirs && !_view.Relations.IsAllied(TribeId.FromRaw(_t[i].Raw), TribeId.FromRaw(_t[j].Raw)))
                {
                    any = true;
                    _t[i].FinishableEnemies.Add(_t[j].Raw);
                }
            }

            if (any) _t[i].FinishableTicks += Tps;
        }

        if (_t.Length > 1 && alive <= 1) Finished = true;
    }

    void WriteTimeline()
    {
        int nu = _unitIds.Length, nb = _buildingIds.Length, nv = _vehicleIds.Length;
        var counts = new int[_t.Length, nu + 2 * nb + nv];
        var hutOcc = new int[_t.Length];
        var bravesHoused = new int[_t.Length];
        var units = _view.Entities.Units;
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly var u = ref units.Read(s);
            if (u.DeathPlusOne != 0) continue;
            int i = AiOf(u.Owner.Raw);
            if (i >= 0 && u.Definition.Value >= 0 && u.Definition.Value < nu) counts[i, u.Definition.Value]++;
            if (i >= 0 && u.InBuilding && TryBuilding(unchecked((long)u.Inside.Raw), out var home) && IsHut(home.Definition.Value))
            {
                hutOcc[i]++;
                if (u.Definition.Value >= 0 && u.Definition.Value < nu && _unitIds[u.Definition.Value] == "brave") bravesHoused[i]++;
            }
        }

        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly var b = ref buildings.Read(s);
            int i = AiOf(b.Owner.Raw);
            if (i < 0 || b.Definition.Value < 0 || b.Definition.Value >= nb) continue;
            if (b.Phase == BuildingPhase.Active) counts[i, nu + b.Definition.Value]++;
            else if (b.Phase == BuildingPhase.Construction || b.Phase == BuildingPhase.Plan) counts[i, nu + nb + b.Definition.Value]++;
        }

        var vehicles = _view.Entities.Vehicles;
        for (int s = 0; s < vehicles.HighWater; s++)
        {
            if (!vehicles.IsAliveSlot(s)) continue;
            ref readonly var v = ref vehicles.Read(s);
            int i = AiOf(v.Owner.Raw);
            if (i >= 0 && v.Definition.Value >= 0 && v.Definition.Value < nv) counts[i, nu + 2 * nb + v.Definition.Value]++;
        }

        for (int i = 0; i < _t.Length; i++)
        {
            var t = _t[i];
            var tribe = TribeId.FromRaw(t.Raw);
            ref readonly var eco = ref _view.Tribes[tribe];
            int charges = 0;
            for (int sp = 0; sp < _view.Spells.SpellCount; sp++) charges += _view.Spells.State(tribe, sp).Charges;
            int idle = 0;
            var own = t.Ai.Units;
            for (int u = 0; u < own.Count; u++) if (own.At(u).Role == UnitRole.Brave && own.At(u).IsIdleOutside) idle++;
            int bornNow = t.Born, bornDelta = bornNow - t.BornAtLastSample;
            t.BornAtLastSample = bornNow;
            int hutsActive = 0;
            for (int b = 0; b < nb; b++) if (IsHut(b)) hutsActive += counts[i, nu + b];
            var sb = new StringBuilder();
            sb.Append(string.Join(",", _tick, (_tick / (60.0 * Tps)).ToString("F1", Inv), t.Raw, eco.People, _view.Tribes.PeopleCap(tribe), eco.Housing, eco.Mana,
                _view.SpellCharging.HeldMana(tribe), charges, idle, t.Ai.Tasks.Count, t.Ai.Squads.Count, t.Ai.Orders.Sent, t.Ai.Orders.Dropped,
                t.Ai.Base.BuildRadius, t.Ai.Base.DefenceRadius, _view.ShamanLife.Deaths(tribe), t.Waves));
            sb.Append(',').Append(bornDelta).Append(',').Append(hutsActive).Append(',').Append(hutOcc[i]).Append(',').Append(bravesHoused[i]);
            for (int c = 0; c < counts.GetLength(1); c++) sb.Append(',').Append(counts[i, c]);
            _timeline.WriteLine(sb.ToString());
        }
    }

    // ---------- end ----------
    public void Finish(string level, ulong seed, int minutes, string end, double wall, uint worldHash, uint aiHash)
    {
        CloseQuietEpisodes(true);
        WriteTimeline();
        for (int i = 0; i < _t.Length; i++)
        {
            foreach (var sq in _t[i].Squads.Values) WriteSquad(_t[i], sq, AiTaskStatus.Running, AiFailReason.None);
            foreach (var kv in _t[i].Tasks)
            {
                var info = kv.Value;
                _tasks.WriteLine(string.Join(",", _t[i].Raw, kv.Key, (AiTaskKind)info.Kind, (AiPriorityClass)info.Class, info.Origin, info.Created, info.Started, -1,
                    "Open", "None", (((info.Started >= 0 ? info.Started : _tick) - info.Created) / (double)Tps).ToString("F1", Inv),
                    info.Started >= 0 ? ((_tick - info.Started) / (double)Tps).ToString("F1", Inv) : "0"));
            }
        }

        // The first tribe that won (an allied victory marks only one winner here; the league plays 1v1).
        int winner = 0;
        for (int i = 0; i < _t.Length && winner == 0; i++) if (_t[i].WonTick >= 0) winner = _t[i].Raw;
        if (winner == 0)
        {
            int aliveCount = 0, last = 0;
            for (int i = 0; i < _t.Length; i++) if (_view.Tribes[TribeId.FromRaw(_t[i].Raw)].People > 0) { aliveCount++; last = _t[i].Raw; }
            if (aliveCount == 1) winner = last;
        }

        var tj = new StringBuilder("[\n");
        for (int i = 0; i < _t.Length; i++)
        {
            var t = _t[i];
            var tribe = TribeId.FromRaw(t.Raw);
            tj.Append("  {");
            J(tj, "tribe", t.Raw); J(tj, "character", t.Ai.Character?.Id); J(tj, "skill", t.Ai.Skill);
            J(tj, "people_end", _view.Tribes[tribe].People); J(tj, "peak", t.Peak); J(tj, "peak_tick", t.PeakTick);
            J(tj, "pop25", t.Pop25); J(tj, "pop50", t.Pop50); J(tj, "pop100", t.Pop100);
            J(tj, "elim_tick", t.ElimTick); J(tj, "won_tick", t.WonTick); J(tj, "winner", t.Raw == winner);
            J(tj, "first_wave_planned", t.FirstWave); J(tj, "first_wave_moving", t.FirstLaunch); J(tj, "first_wave_engaged", t.FirstArrive);
            J(tj, "first_vehicle", t.FirstVehicle); J(tj, "first_cast", t.FirstCast);
            JD(tj, "first_unit", t.FirstUnit); JD(tj, "first_building", t.FirstBuilding); JD(tj, "casts", t.Casts);
            J(tj, "idle_brave_pct", t.BraveSamples > 0 ? Math.Round(100.0 * t.IdleSamples / t.BraveSamples, 2) : 0);
            J(tj, "longest_no_new_task_s", t.LongestNoTask / Tps);
            J(tj, "born", t.Born); J(tj, "trained", t.Trained); J(tj, "deaths", t.Deaths); J(tj, "kills", t.Kills);
            J(tj, "converted_in", t.Converted); J(tj, "converted_away", t.LostToConvert);
            J(tj, "buildings_done", t.BuildingsDone); J(tj, "buildings_lost", t.BuildingsLost); J(tj, "buildings_razed", t.BuildingsRazed);
            J(tj, "vehicles_made", t.VehiclesMade); J(tj, "boarded", t.Boarded); J(tj, "waves", t.Waves); J(tj, "defence_episodes", t.Episodes);
            J(tj, "shaman_deaths", _view.ShamanLife.Deaths(tribe)); J(tj, "orders_sent", t.Ai.Orders.Sent); J(tj, "orders_dropped", t.Ai.Orders.Dropped);
            J(tj, "tasks_added", t.Ai.Tasks.Added);
            int finElim = 0;
            foreach (int raw in t.FinishableEnemies) { int k2 = AiOf(raw); if (k2 >= 0 && _view.Tribes[TribeId.FromRaw(raw)].People == 0) finElim++; }
            J(tj, "finishable_min", Math.Round(t.FinishableTicks / (60.0 * Tps), 2)); J(tj, "finishable_enemies", t.FinishableEnemies.Count); J(tj, "finishable_eliminated", finElim); J(tj, "build_radius_end", t.Ai.Base.BuildRadius, last: true);
            tj.Append(i + 1 < _t.Length ? "},\n" : "}\n");
        }

        tj.Append("]\n");
        File.WriteAllText(Path.Combine(_dir, "tribes.json"), tj.ToString());

        var meta = new StringBuilder("{");
        J(meta, "level", level); J(meta, "seed", (long)seed); J(meta, "minutes", minutes); J(meta, "end", end); J(meta, "end_tick", _tick);
        J(meta, "tribes", _t.Length); J(meta, "winner", winner); J(meta, "cells", _cells);
        J(meta, "world_hash", worldHash.ToString("x8")); J(meta, "ai_hash", aiHash.ToString("x8")); J(meta, "wall_s", Math.Round(wall, 1));
        J(meta, "tps", Tps, last: true);
        meta.Append("}\n");
        File.WriteAllText(Path.Combine(_dir, "meta.json"), meta.ToString());

        using (var c = W("counters.csv"))
        {
            c.WriteLine("key,value");
            var keys = new List<string>(_counters.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (var key in keys) c.WriteLine(key + "," + _counters[key]);
        }

        _timeline.Dispose(); _events.Dispose(); _tasks.Dispose(); _squads.Dispose(); _defence.Dispose(); _aiLog.Dispose();
    }

    static void J(StringBuilder sb, string key, object value, bool last = false)
    {
        sb.Append('"').Append(key).Append("\":");
        switch (value)
        {
            case null: sb.Append("null"); break;
            case string s: sb.Append('"').Append(s.Replace("\"", "'")).Append('"'); break;
            case bool b: sb.Append(b ? "true" : "false"); break;
            case double d: sb.Append(d.ToString("R", Inv)); break;
            default: sb.Append(Convert.ToString(value, Inv)); break;
        }

        if (!last) sb.Append(',');
    }

    static void JD<TV>(StringBuilder sb, string key, Dictionary<string, TV> d)
    {
        sb.Append('"').Append(key).Append("\":{");
        bool first = true;
        foreach (var kv in d)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('"').Append(kv.Key).Append("\":").Append(Convert.ToString(kv.Value, Inv));
        }

        sb.Append("},");
    }
}
