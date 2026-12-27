// StudyProbe: read-only measurements for behaviour studies ("how often, with what, where, and why not"), written next to the
// recorder's tables. Never changes the match: the hashes equal an unprobed run.
//   study_start.csv      one row per tribe after 60 s: the land it was given (flat, steep, trees, wild, enemies, limits).
// study_sums.csv bucket (5 min), tribe, metric, value: sums of the per-second samples.
//   study_attacks.csv    one row per squad (join squads.csv by tribe and task): who went, how, with which spells.
//   study_casts.csv      one row per cast: where, who was near, what it did.
//   study_incursions.csv one row per visit of enemy soldiers to a tribe's land: force, transport, answer, outcome.
//   study_gaps.csv       every stretch of 30 s or more in which nobody could see the tribe do anything.
// Duty = who holds a unit: free, post, script or the kind of its task. Zone = own, enemy or field (within 8 cells of a building).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.AI;
using Populous.AI.Claims;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Matches;
using Populous.Simulation.Movement;
using Populous.Simulation.Spells;

sealed partial class StudyProbe
{
    const int Tps = TickRate.DefaultTicksPerSecond;
    const int BucketTicks = 5 * 60 * Tps;
    const int TerritoryCells = 8;             // a cell this near a standing building is that tribe's land
    const int StillTicks = 10 * Tps;          // a unit on its spot this long looks idle
    const int QuietTicks = 30 * Tps;          // a tribe without a visible action this long looks asleep
    const int StartCells = 20;                // the start land measured by study_start.csv
    const int FlatStep = 160, SteepStep = 384; // height steps of a cell, as the map generator's "steep" marks
    const int MaxRaw = TribeId.MaxTribes;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly string[] Groups = { "brave", "soldier", "preacher", "shaman", "spy", "other" };
    static readonly string[] States = { "in_hut", "in_tower", "in_train", "in_other", "ride", "fight", "work", "worship", "cast", "move", "stuck", "pause", "stand_free", "stand_post", "stand_task" };
    const int InHut = 0, InTower = 1, InTrain = 2, InOther = 3, Ride = 4, Fight = 5, Work = 6, Worship = 7, Cast = 8, Move = 9, Stuck = 10, Pause = 11, StandFree = 12, StandPost = 13, StandTask = 14;
    const int Brave = 0, Soldier = 1, Preacher = 2, Shaman = 3, Spy = 4, Other = 5;
    const int DutyFree = 0, DutyPost = 1, DutyScript = 2, DutyTask = 3; // DutyTask + task kind

    readonly Match _match;
    readonly IWorldView _view;
    readonly AiSystem _ai;
    readonly string _dir;
    readonly int _cells, _mask, _spells;
    readonly string[] _unitIds, _buildingIds, _spellIds, _duties;
    readonly int[] _group;                    // by unit definition
    readonly BuildingRoles[] _roles;          // by building definition
    readonly bool[] _isHut;
    readonly bool[] _sea0;                    // cell under water at tick 0
    readonly byte[] _land;                    // cell -> tribes (bit raw - 1) whose land it is
    readonly T[] _byRaw = new T[MaxRaw + 1];
    readonly List<T> _tribes = new List<T>();
    readonly StreamWriter _sums, _gaps;
    Track[] _track = new Track[1024];         // by unit slot
    long _tick;
    int _bucket;

    struct Track { public ulong Id; public int RawX, RawZ, Cell; public long StillSince, RodeAt, BridgedAt; }

    sealed class T
    {
        public TribeAi Ai; public TribeId Tribe; public int Raw; public byte Bit;
        public readonly Dictionary<string, double> Sum = new Dictionary<string, double>();
        public readonly int[,] State = new int[6, 15];
        public int[] Stand; public int[,] Duty;
        public int Soldiers;
        public long LastVisible; public string GapInfo; public bool Bases, Found;
        public void Add(string metric, double value = 1) { Sum.TryGetValue(metric, out double v); Sum[metric] = v + value; }
    }

    public StudyProbe(Match match, AiSystem ai, string dir)
    {
        _match = match;
        _view = match.View;
        _ai = ai;
        _dir = dir;
        _cells = _view.Map.Metrics.CellsPerSide;
        _mask = _cells - 1;
        _spells = _view.Spells.SpellCount;
        var src = _view.Definitions.Source;
        _unitIds = new string[src.Units.Count];
        _group = new int[_unitIds.Length];
        for (int i = 0; i < _unitIds.Length; i++) { _unitIds[i] = src.Units[i].Id; _group[i] = GroupOf(_unitIds[i]); }
        _buildingIds = new string[src.Buildings.Count];
        _roles = new BuildingRoles[_buildingIds.Length];
        _isHut = new bool[_buildingIds.Length];
        for (int i = 0; i < _buildingIds.Length; i++)
        {
            _buildingIds[i] = src.Buildings[i].Id;
            _roles[i] = src.Buildings[i].Roles;
            _isHut[i] = _buildingIds[i].StartsWith("hut", StringComparison.Ordinal);
        }

        _spellIds = new string[Math.Max(_spells, 1)];
        for (int i = 0; i < src.Spells.Count; i++)
        {
            int idx = _view.Spells.IndexOf(src.Spells[i].Id);
            if (idx >= 0 && idx < _spellIds.Length) _spellIds[idx] = src.Spells[i].Id;
        }

        var kinds = Enum.GetValues(typeof(AiTaskKind));
        int top = 0;
        foreach (AiTaskKind k in kinds) top = Math.Max(top, (int)k);
        _duties = new string[DutyTask + top + 1];
        _duties[DutyFree] = "free"; _duties[DutyPost] = "post"; _duties[DutyScript] = "script";
        for (int k = 0; k <= top; k++) _duties[DutyTask + k] = ((AiTaskKind)k).ToString();

        _sea0 = new bool[_cells * _cells];
        for (int z = 0; z < _cells; z++)
            for (int x = 0; x < _cells; x++) _sea0[x + z * _cells] = IsSea(x, z);
        _land = new byte[_cells * _cells];
        for (int i = 0; i < ai.Count; i++)
        {
            var tribe = ai.At(i);
            var t = new T { Ai = tribe, Tribe = tribe.Tribe, Raw = tribe.Tribe.Raw, Bit = (byte)(1 << (tribe.Tribe.Raw - 1)), Stand = new int[_duties.Length], Duty = new int[6, _duties.Length] };
            _tribes.Add(t);
            _byRaw[t.Raw] = t;
        }

        _sums = W("study_sums.csv", "bucket,tribe,metric,value");
        _gaps = W("study_gaps.csv", "tribe,start,end,dur_s,military,construction,training,posture,goal,people,soldiers,known_bases");
        OpenCombat();
    }

    StreamWriter W(string name, string header)
    {
        var w = new StreamWriter(Path.Combine(_dir, name), false, new UTF8Encoding(false), 1 << 16);
        w.WriteLine(header);
        return w;
    }

    static int GroupOf(string unit)
    {
        switch (unit)
        {
            case "brave": return Brave;
            case "warrior": case "firewarrior": return Soldier;
            case "preacher": return Preacher;
            case "shaman": return Shaman;
            case "spy": return Spy;
            default: return Other;
        }
    }

    public void OnTick()
    {
        _tick = _view.Tick;
        ReadEvents();
        if (_tick % Tps != 0) return;
        if (_tick % (5 * Tps) == 0) RefreshLand();
        ScanUnits();
        for (int i = 0; i < _tribes.Count; i++) if (_view.Tribes[_tribes[i].Tribe].People > 0) SampleTribe(_tribes[i]);
        SampleSquads();
        CloseIncursions(false);
        CloseCasts(false);
        if (_tick == 60 * Tps) WriteStart();
        if (_tick / BucketTicks != _bucket) { FlushSums(); _bucket = (int)(_tick / BucketTicks); }
    }

    public void Finish()
    {
        for (int i = 0; i < _tribes.Count; i++) CloseGap(_tribes[i]);
        CloseIncursions(true);
        CloseCasts(true);
        CloseCombat();
        FlushSums();
        _sums.Dispose();
        _gaps.Dispose();
    }

    void FlushSums()
    {
        foreach (T t in _tribes)
        {
            for (int g = 0; g < Groups.Length; g++)
            {
                for (int s = 0; s < States.Length; s++) if (t.State[g, s] != 0) t.Add("u:" + Groups[g] + ":" + States[s], t.State[g, s]);
                for (int d = 0; d < _duties.Length; d++) if (t.Duty[g, d] != 0) t.Add("duty:" + Groups[g] + ":" + _duties[d], t.Duty[g, d]);
            }

            for (int d = 0; d < _duties.Length; d++) if (t.Stand[d] != 0) t.Add("stand:" + _duties[d], t.Stand[d]);
            Array.Clear(t.State, 0, t.State.Length);
            Array.Clear(t.Duty, 0, t.Duty.Length);
            Array.Clear(t.Stand, 0, t.Stand.Length);
            foreach (var kv in t.Sum) _sums.WriteLine(string.Join(",", _bucket.ToString(Inv), t.Raw.ToString(Inv), kv.Key, kv.Value.ToString("0.###", Inv)));
            t.Sum.Clear();
        }
    }

    // ---------- geometry ----------
    int CellX(WorldCoord p) => (p.RawX >> MapMetrics.SubUnitsPerCellShift) & _mask;
    int CellZ(WorldCoord p) => (p.RawZ >> MapMetrics.SubUnitsPerCellShift) & _mask;
    int CellIndex(WorldCoord p) => CellX(p) + CellZ(p) * _cells;

    int Wrap(int d)
    {
        d &= _mask;
        return d > _cells / 2 ? d - _cells : d;
    }

    int Dist2(int a, int b)
    {
        int dx = Wrap((a & _mask) - (b & _mask)), dz = Wrap(a / _cells - b / _cells);
        return dx * dx + dz * dz;
    }

    double Dist(int a, int b) => Math.Sqrt(Dist2(a, b));

    bool IsSea(int x, int z)
    {
        var h = _view.Map.Heights;
        int x1 = (x + 1) & _mask, z1 = (z + 1) & _mask;
        return h[x, z] == 0 && h[x1, z] == 0 && h[x, z1] == 0 && h[x1, z1] == 0;
    }

    int Step(int x, int z)
    {
        var h = _view.Map.Heights;
        int x1 = (x + 1) & _mask, z1 = (z + 1) & _mask;
        int a = h[x, z], b = h[x1, z], c = h[x, z1], d = h[x1, z1];
        return Math.Max(Math.Max(a, b), Math.Max(c, d)) - Math.Min(Math.Min(a, b), Math.Min(c, d));
    }

    void RefreshLand()
    {
        Array.Clear(_land, 0, _land.Length);
        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner.Raw == 0 || b.Phase != BuildingPhase.Active && b.Phase != BuildingPhase.Construction) continue;
            byte bit = (byte)(1 << (b.Owner.Raw - 1));
            int cx = CellX(b.Transform.Position), cz = CellZ(b.Transform.Position);
            for (int dz = -TerritoryCells; dz <= TerritoryCells; dz++)
                for (int dx = -TerritoryCells; dx <= TerritoryCells; dx++)
                    if (dx * dx + dz * dz <= TerritoryCells * TerritoryCells) _land[((cx + dx) & _mask) + ((cz + dz) & _mask) * _cells] |= bit;
        }
    }

    /// <summary>own, enemy or field: whose land the cell is for that tribe (its own wins).</summary>
    string Zone(T t, int cell)
    {
        byte land = _land[cell];
        return (land & t.Bit) != 0 ? "own" : (land & ~_friends[t.Raw]) != 0 ? "enemy" : "field";
    }

    // ---------- units ----------
    int DutyOf(EntityId id, T t)
    {
        ClaimOwner owner = t.Ai.Claims.OwnerOf(id);
        if (owner.IsNone) return DutyFree;
        if (owner.IsPost) return DutyPost;
        if (owner.IsScript) return DutyScript;
        return t.Ai.Tasks.IsLive(owner.Task) ? DutyTask + (int)t.Ai.Tasks.Get(owner.Task).Kind : DutyFree;
    }

    static bool IsAlive(in UnitData u) => u.DeathPlusOne == 0 && u.Life == Populous.Simulation.Units.UnitLife.Alive;

    void ScanUnits()
    {
        var units = _view.Entities.Units;
        if (units.HighWater > _track.Length) Array.Resize(ref _track, Math.Max(units.HighWater, _track.Length * 2));
        foreach (T t in _tribes) t.Soldiers = 0;
        BeginPresence();
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly UnitData u = ref units.Read(s);
            if (u.Owner.Raw == 0 || !IsAlive(u)) continue;
            T t = _byRaw[u.Owner.Raw];
            if (t == null) continue;
            EntityId id = units.IdAt(s);
            ref Track k = ref _track[s];
            WorldCoord p = u.Transform.Position;
            if (k.Id != id.Raw) k = new Track { Id = id.Raw, RawX = p.RawX, RawZ = p.RawZ, StillSince = _tick, RodeAt = -1, BridgedAt = -1 };
            k.Cell = CellIndex(p);
            const int still = 1 << (MapMetrics.SubUnitsPerCellShift - 2); // a quarter of a cell
            if (Math.Abs(p.RawX - k.RawX) > still || Math.Abs(p.RawZ - k.RawZ) > still) { k.RawX = p.RawX; k.RawZ = p.RawZ; k.StillSince = _tick; }
            if (u.InVehicle) k.RodeAt = _tick;
            else if (_sea0[k.Cell] && !IsSea(k.Cell & _mask, k.Cell / _cells)) k.BridgedAt = _tick;

            int g = u.Definition.Value >= 0 && u.Definition.Value < _group.Length ? _group[u.Definition.Value] : Other;
            int duty = DutyOf(id, t);
            int state = StateOf(u, k, duty);
            t.State[g, state]++;
            t.Duty[g, duty]++;
            if (g == Soldier) t.Soldiers++;
            if (state >= StandFree) t.Stand[duty]++;
            if (g == Soldier || g == Preacher || g == Shaman) Presence(t, id, k, u, g, duty);
        }
    }

    int StateOf(in UnitData u, in Track k, int duty)
    {
        if (u.InVehicle) return Ride;
        if (u.InBuilding)
        {
            var buildings = _view.Entities.Buildings;
            if (!buildings.TryRead(u.Inside, out int slot)) return InOther;
            int def = buildings.Read(slot).Definition.Value;
            if (_isHut[def]) return InHut;
            if (_buildingIds[def] == "tower") return InTower;
            return (_roles[def] & BuildingRoles.Training) != 0 ? InTrain : InOther;
        }

        ActivityKind a = u.Activity.Kind;
        if (a == ActivityKinds.Fight || a == ActivityKinds.Attack || a == ActivityKinds.Preach || a == ActivityKinds.Listen || a == ActivityKinds.ReturnFire
            || a == ActivityKinds.SetFire || a == ActivityKinds.Sabotage || a == ActivityKinds.FlyingHunter || a == ActivityKinds.Flee) return Fight;
        if (a == ActivityKinds.GatherWood || a == ActivityKinds.DropWood || a == ActivityKinds.FetchWood || a == ActivityKinds.Build || a == ActivityKinds.Dismantle
            || a == ActivityKinds.VehicleWork) return Work;
        if (a == ActivityKinds.Worship) return Worship;
        if (a == ActivityKinds.Cast) return Cast;
        long stood = _tick - k.StillSince;
        if (stood < 2 * Tps) return Move;
        if (stood < StillTicks) return Pause;
        MoveStatus m = u.Movement.Status;
        if (m != MoveStatus.Idle && (a == ActivityKinds.MoveOrder || a == ActivityKinds.EnterBuilding || a == ActivityKinds.Board)) return Stuck;
        return duty == DutyFree ? StandFree : duty == DutyPost ? StandPost : StandTask;
    }

    // ---------- tribe ----------
    static string WaitOf(T t, AiModuleId id)
    {
        switch (t.Ai.Module(id))
        {
            case MilitaryModule m: return m.Wait.ToString();
            case ConstructionModule c: return c.Wait.ToString();
            case TrainingModule r: return r.Wait.ToString();
            default: return "Off";
        }
    }

    void SampleTribe(T t)
    {
        t.Add("secs");
        string mil = WaitOf(t, AiModuleId.Military), con = WaitOf(t, AiModuleId.Construction), tra = WaitOf(t, AiModuleId.Training);
        t.Add("wait_mil:" + mil);
        t.Add("wait_con:" + con);
        t.Add("wait_train:" + tra);
        var st = t.Ai.StrategyState;
        t.Add("posture:" + st.Posture);
        t.Add("goal:" + (st.HasMilitaryGoal ? st.MilitaryGoal.ToString() : "none"));
        t.Add("econ:" + (st.HasEconomicGoal ? st.EconomicGoal.ToString() : "none"));
        SampleShaman(t);
        SamplePosts(t);
        if (_tick % (5 * Tps) == 0) SampleKnowledge(t);
        if (_tick % (60 * Tps) == 0) SampleBase(t);
        for (int s = 0; s < _spells; s++) if (_view.Spells.State(t.Tribe, s).Shots > 0) t.Add("held:" + _spellIds[s]);

        long quiet = _tick - t.LastVisible;
        if (quiet < QuietTicks) return;
        t.Add("quiet_s", quiet < QuietTicks + Tps ? QuietTicks / Tps : 1);
        t.Add("quiet:mil:" + mil);
        t.Add("quiet:con:" + con);
        t.Add("quiet:train:" + tra);
        t.GapInfo ??= string.Join(",", mil, con, tra, st.Posture, st.HasMilitaryGoal ? st.MilitaryGoal.ToString() : "none",
            _view.Tribes[t.Tribe].People.ToString(Inv), t.Soldiers.ToString(Inv), t.Bases ? "1" : "0");
    }

    void Visible(T t)
    {
        if (t == null) return;
        CloseGap(t);
        t.LastVisible = _tick;
    }

    void CloseGap(T t)
    {
        if (t.GapInfo == null) return;
        _gaps.WriteLine(string.Join(",", t.Raw.ToString(Inv), t.LastVisible.ToString(Inv), _tick.ToString(Inv), ((_tick - t.LastVisible) / Tps).ToString(Inv), t.GapInfo));
        t.GapInfo = null;
    }

    void SamplePosts(T t)
    {
        var plan = t.Ai.Defence;
        for (int i = 0; i < plan.Count; i++)
        {
            ref DefencePost p = ref plan.At(i);
            string k = "post_" + p.Kind;
            t.Add(k + "_n");
            t.Add(k + "_wanted", p.Wanted);
            t.Add(k + "_held", p.Held);
        }
    }

    void SampleKnowledge(T t)
    {
        int known = 0, alive = 0;
        foreach (T e in _tribes)
        {
            if (e == t || !_view.Relations.AreEnemies(t.Tribe, e.Tribe) || _view.Tribes[e.Tribe].People == 0) continue;
            alive++;
            if (t.Ai.Knowledge.Estimate(e.Tribe, _tick, _view.Map.Metrics).HasBase) known++;
        }

        if (known > 0 && !t.Found) { t.Found = true; t.Add("first_base_s", _tick / Tps); }
        t.Bases = known > 0;
        t.Add("alive_enemies", alive);
        t.Add("known_bases", known);
        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner != t.Tribe || b.Phase != BuildingPhase.Active || _buildingIds[b.Definition.Value] != "tower") continue;
            t.Add("tower_n");
            foreach (EntityId who in _view.Rosters.Of(s, RosterKind.Occupants))
                if (_view.Entities.Units.TryRead(who, out int us)) t.Add("tower_by:" + _unitIds[_view.Entities.Units.Read(us).Definition.Value]);
            if (_view.Rosters.Count(s, RosterKind.Occupants) > 0) t.Add("tower_manned");
        }
    }

    // Once a minute: how the base has spread, and how much of the land the tribe has explored.
    void SampleBase(T t)
    {
        var sites = new List<int>();
        var buildings = _view.Entities.Buildings;
        int plans = 0, works = 0;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner != t.Tribe) continue;
            if (b.Phase == BuildingPhase.Plan) plans++;
            else if (b.Phase == BuildingPhase.Construction) works++;
            else if (b.Phase == BuildingPhase.Active) sites.Add(CellIndex(b.Transform.Position));
        }

        int land = 0, seen = 0, mine = 0;
        var vis = _view.Visibility;
        for (int c = 0; c < _land.Length; c++)
        {
            if ((_land[c] & t.Bit) != 0) mine++;
            if (_sea0[c]) continue;
            land++;
            if (vis.IsExplored(t.Tribe, c)) seen++;
        }

        t.Add("g_n");
        t.Add("g:buildings", sites.Count);
        t.Add("g:plans", plans);
        t.Add("g:works", works);
        t.Add("g:land_cells", mine);
        t.Add("g:explored_pct", land > 0 ? 100.0 * seen / land : 100);
        t.Add("g:build_radius", t.Ai.Base.BuildRadius);
        t.Add("g:expansion", t.Ai.Base.Expansion);
        if (sites.Count == 0 || !t.Ai.Base.HasCentre) return;
        int centre = CellIndex(t.Ai.Base.Centre);
        double far = 0, sum = 0;
        foreach (int c in sites) { double d = Dist(c, centre); far = Math.Max(far, d); sum += d; }
        t.Add("g:far_building", far);
        t.Add("g:mean_building", sum / sites.Count);
        t.Add("g:clusters", Clusters(sites, 14));
    }

    int Clusters(List<int> sites, int reach)
    {
        var done = new bool[sites.Count];
        var queue = new Queue<int>();
        int n = 0;
        for (int i = 0; i < done.Length; i++)
        {
            if (done[i]) continue;
            n++;
            done[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int a = queue.Dequeue();
                for (int j = 0; j < done.Length; j++)
                    if (!done[j] && Dist2(sites[a], sites[j]) <= reach * reach) { done[j] = true; queue.Enqueue(j); }
            }
        }

        return n;
    }

    // ---------- start land ----------
    void WriteStart()
    {
        using var w = W("study_start.csv", "tribe,side,tribes,level_land_pct,level_steep_pct,level_trees,start_land_pct,start_flat_pct,start_steep_pct,start_relief,start_trees,start_wild,near_enemy,foot_enemies,max_pop,max_buildings,exploration,line_of_sight,spells,buildings");
        int land = 0, steep = 0;
        for (int z = 0; z < _cells; z++)
            for (int x = 0; x < _cells; x++)
            {
                if (_sea0[x + z * _cells]) continue;
                land++;
                if (Step(x, z) > SteepStep) steep++;
            }

        int trees = CountTrees(-1);
        foreach (T t in _tribes)
        {
            int centre = StartCell(t), circle = 0, l = 0, flat = 0, st = 0, lo = int.MaxValue, hi = 0;
            for (int dz = -StartCells; dz <= StartCells; dz++)
                for (int dx = -StartCells; dx <= StartCells; dx++)
                {
                    if (dx * dx + dz * dz > StartCells * StartCells) continue;
                    circle++;
                    int x = (centre + dx) & _mask, z = (centre / _cells + dz) & _mask;
                    if (_sea0[x + z * _cells]) continue;
                    l++;
                    int step = Step(x, z), h = _view.Map.Heights[x, z];
                    if (step <= FlatStep) flat++; else if (step > SteepStep) st++;
                    lo = Math.Min(lo, h); hi = Math.Max(hi, h);
                }

            double near = 9999;
            int foot = 0;
            foreach (T e in _tribes)
            {
                if (e == t || !_view.Relations.AreEnemies(t.Tribe, e.Tribe)) continue;
                near = Math.Min(near, Dist(centre, StartCell(e)));
                if (t.Ai.Shared.Map != null && t.Ai.Shared.Map.Reachable(_view, StartPoint(t), StartPoint(e), MoveDomain.Foot)) foot++;
            }

            int spells = 0, builds = 0;
            for (int s = 0; s < _spells; s++) if (_view.Spells.State(t.Tribe, s).Shots >= 0 && _spellIds[s] != null) spells++;
            for (int b = 0; b < _buildingIds.Length; b++) if (_view.Tribes.IsAvailable(t.Tribe, DefinitionIndex.FromInt(b))) builds++;
            w.WriteLine(string.Join(",", t.Raw.ToString(Inv), _cells.ToString(Inv), _tribes.Count.ToString(Inv), Pct(land, _cells * _cells), Pct(steep, land), trees.ToString(Inv),
                Pct(l, circle), Pct(flat, circle), Pct(st, circle), (l > 0 ? hi - lo : 0).ToString(Inv), CountTrees(centre).ToString(Inv), CountWild(centre).ToString(Inv),
                near.ToString("0.0", Inv), foot.ToString(Inv), _view.Tribes[t.Tribe].MaxPopulation.ToString(Inv), _match.World.Tribes.MaxBuildings(t.Tribe).ToString(Inv),
                _view.Visibility.ExplorationOn ? "1" : "0", _view.Visibility.LineOfSightOn ? "1" : "0", spells.ToString(Inv), builds.ToString(Inv)));
        }
    }

    static string Pct(int part, int whole) => (whole > 0 ? 100.0 * part / whole : 0).ToString("0.0", Inv);

    WorldCoord StartPoint(T t) => t.Ai.Base.HasCentre ? t.Ai.Base.Centre : _view.Sites.TryGetCentre(t.Tribe, out WorldCoord p) ? p : default;

    int StartCell(T t) => CellIndex(StartPoint(t));

    int CountTrees(int centre)
    {
        var scenery = _view.Entities.Scenery;
        int n = 0;
        for (int s = 0; s < scenery.HighWater; s++)
        {
            if (!scenery.IsAliveSlot(s)) continue;
            ref readonly SceneryData item = ref scenery.Read(s);
            if ((_view.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Tree) == 0) continue;
            if (centre < 0 || Dist2(CellIndex(item.Transform.Position), centre) <= StartCells * StartCells) n++;
        }

        return n;
    }

    int CountWild(int centre)
    {
        var units = _view.Entities.Units;
        int n = 0;
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly UnitData u = ref units.Read(s);
            if (u.Owner.Raw == 0 && _unitIds[u.Definition.Value] == "wild" && Dist2(CellIndex(u.Transform.Position), centre) <= 24 * 24) n++;
        }

        return n;
    }
}
