// NavProbe: read-only watcher of every tribe/wild person's movement. Writes nav_episodes.csv + nav_counters.csv.
// Episode kinds: frozen (moving, walked <128 u in 10 s), noprog (moving, walks but best distance to goal not -512 u in 30 s),
// failed / medlost / unreach (status held >=10 s), stranded (standing on an unusable land node >=10 s, outside), failloop (>=4 MoverFailed in 60 s).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;

sealed class NavProbe
{
    static readonly string[] HoldKinds = { "failed", "medlost", "unreach" };
    const int Every = 24;            // ticks between samples
    const int Tps = Populous.Data.Timing.TickRate.DefaultTicksPerSecond;
    const int FrozenTicks = 10 * Tps, NoProgTicks = 30 * Tps, HoldTicks = 10 * Tps, LoopTicks = 60 * Tps;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly World _w;
    readonly Match _m;
    readonly StreamWriter _out, _fails; int _failRows;
    readonly NavLayer _land;
    readonly string[] _unitIds;
    readonly Dictionary<ulong, S> _s = new Dictionary<ulong, S>();
    readonly Dictionary<string, long> _c = new Dictionary<string, long>();
    readonly HashSet<ulong> _seen = new HashSet<ulong>();
    long _tick;

    sealed class Ep { public string Kind; public long Start; public int X, Z; public long Walked; public string Act; public int Status; public int Gx, Gz; public int Dist; public string Extra; public int F0, Slope0; }

    sealed class S
    {
        public int Lx, Lz;                       // last sample position (units)
        public long WalkWindow; public long WindowStart; public Queue<(long t, int d)> Steps = new Queue<(long, int)>();
        public int GoalX = int.MinValue, GoalZ; public int Best; public long BestTick;
        public int Status; public long StatusSince;
        public long StrandSince = -1;
        public Queue<long> Fails = new Queue<long>();
        public Dictionary<string, Ep> Open = new Dictionary<string, Ep>();
        public bool WasUnreach; public int UnreachMaxCounter; public long UnreachSince = -1;
        public long LastSeen; public bool Init;
    }

    string UnitName(int definition) => definition >= 0 && definition < _unitIds.Length ? _unitIds[definition] : "unit";

    public NavProbe(Match m, string dir)
    {
        _m = m;
        _w = m.World;
        _land = _w.Navigation.ById("land");
        var src = _w.Definitions.Source;
        _unitIds = new string[src.Units.Count];
        for (int i = 0; i < _unitIds.Length; i++) _unitIds[i] = src.Units[i].Id;
        _out = new StreamWriter(Path.Combine(dir, "nav_episodes.csv"), false, new UTF8Encoding(false), 1 << 16);
        _fails = new StreamWriter(Path.Combine(dir, "nav_fails.csv"), false, new UTF8Encoding(false), 1 << 16);
        _fails.WriteLine("tick,status,unit,owner,act,x,z,node_usable,flags,nudge_ok,gx,gz,goal_usable,gflags,greq_x,greq_z,unreached,reg_s,reg_g,conn,cached,dist,repath,route_none");
        _out.WriteLine("kind,start,dur_s,end,unit,id,owner,act,step,status,x,z,f0,flags,slope,gx,gz,dist0,dist1,walked,repath,navctr,health,connected,goal_flags,form,extra");
    }

    void Count(string k, long n = 1) { _c.TryGetValue(k, out long v); _c[k] = v + n; }

    public void OnTick()
    {
        _tick = _w.Tick;
        var span = _m.Events.Events;
        for (int n = 0; n < span.Length; n++)
        {
            ref readonly SimEvent e = ref span[n];
            if (e.Kind == SimEventKinds.MoverFailed)
            {
                EntityId id = MovementEvents.ReadId(e);
                if (id.Kind != EntityKind.Unit || !_w.Entities.Units.IsAlive(id)) { Count("failed_ev.other"); continue; }
                ref UnitData u = ref _w.Entities.Units.Get(id);
                Count("failed_ev.s" + e.B + "." + ActivityKinds.NameOf(u.Activity.Kind));
                if (_failRows++ < 4000) LogFail(e, in u);
                var st = Get(id.Raw);
                st.Fails.Enqueue(_tick);
                while (st.Fails.Count > 0 && st.Fails.Peek() < _tick - LoopTicks) st.Fails.Dequeue();
                if (st.Fails.Count >= 4 && !st.Open.ContainsKey("failloop")) OpenEp(st, "failloop", id, in u, "s" + e.B);
            }
            else if (e.Kind == SimEventKinds.MoverUnreachable || e.Kind == SimEventKinds.ShamanUnreachable)
            {
                EntityId.TryFromRaw((ulong)e.B, out EntityId id);
                if (id.Kind == EntityKind.Unit && _w.Entities.Units.IsAlive(id))
                {
                    ref UnitData u = ref _w.Entities.Units.Get(id);
                    Count("unreach_ev." + UnitName(u.Definition.Value));
                }
            }
            else if (e.Kind == EffectEvents.UnitDied)
            {
                EntityId.TryFromRaw((ulong)e.A, out EntityId id);
                if (_s.TryGetValue(id.Raw, out var st))
                {
                    if (st.WasUnreach) Count("died_while_unreach");
                    CloseAll(st, "died" + e.B, id);
                    _s.Remove(id.Raw);
                }
            }
        }

        if (_tick % Every != 0) return;
        var pool = _w.Entities.Units;
        _seen.Clear();
        foreach (int slot in pool.Slots)
        {
            if (!pool.IsAliveSlot(slot)) continue;
            EntityId id = pool.IdAt(slot);
            ref UnitData u = ref pool.AtSlot(slot);
            if (u.Life != Populous.Simulation.Units.UnitLife.Alive) continue;
            _seen.Add(id.Raw);
            Sample(id, ref u);
        }

        if (_tick % (Every * 100) == 0)
        {
            var gone = new List<ulong>();
            foreach (var kv in _s) if (!_seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var k in gone) { EntityId.TryFromRaw(k, out var id); CloseAll(_s[k], "gone", id); _s.Remove(k); }
        }
    }

    S Get(ulong raw)
    {
        if (!_s.TryGetValue(raw, out var st)) { st = new S { LastSeen = _tick, StatusSince = _tick, WindowStart = _tick }; _s[raw] = st; }
        return st;
    }

    void Sample(EntityId id, ref UnitData u)
    {
        var st = Get(id.Raw);
        bool fresh = !st.Init; st.Init = true;
        var p = u.Transform.Position;
        int x = p.UnitsX, z = p.UnitsZ;
        int step = fresh ? 0 : _w.Map.Metrics.DistanceUnits(WorldCoord.FromUnits(st.Lx, st.Lz), p);
        st.Lx = x; st.Lz = z; st.LastSeen = _tick;
        bool inside = u.Inside != EntityId.None;
        ref MoverState m = ref u.Movement;
        bool offFeet = m.IsOffFeet;

        st.Steps.Enqueue((_tick, step)); st.WalkWindow += step;
        while (st.Steps.Count > 0 && st.Steps.Peek().t <= _tick - FrozenTicks) st.WalkWindow -= st.Steps.Dequeue().d;
        foreach (var ep in st.Open.Values) ep.Walked += step;

        int status = (int)m.Status;
        if (status != st.Status) { st.Status = status; st.StatusSince = _tick; }

        bool moving = m.IsMoving && !inside && !offFeet;
        // goal progress
        int gx = m.Goal.UnitsX, gz = m.Goal.UnitsZ;
        int dist = _w.Map.Metrics.DistanceUnits(p, m.Goal);
        if (moving)
        {
            if (gx != st.GoalX || gz != st.GoalZ) { st.GoalX = gx; st.GoalZ = gz; st.Best = dist; st.BestTick = _tick; st.WindowStart = _tick; CloseKind(st, "noprog", "goal", id, ref u); CloseKind(st, "frozen", "goal", id, ref u); }
            else if (dist < st.Best - 512) { st.Best = dist; st.BestTick = _tick; CloseKind(st, "noprog", "progress", id, ref u); }
            if (_tick - st.BestTick >= NoProgTicks && !st.Open.ContainsKey("noprog") && !st.Open.ContainsKey("frozen") && st.WalkWindow >= 128) OpenEp(st, "noprog", id, in u, "");
            if (_tick - st.WindowStart >= FrozenTicks && st.WalkWindow < 128 && !st.Open.ContainsKey("frozen") && m.Formation == 0) OpenEp(st, "frozen", id, in u, "");
            if (st.WalkWindow >= 512) CloseKind(st, "frozen", "moved", id, ref u);
        }
        else
        {
            st.GoalX = int.MinValue;
            CloseKind(st, "noprog", "stopped", id, ref u);
            CloseKind(st, "frozen", "stopped", id, ref u);
        }

        string hk = m.Status == MoveStatus.Failed ? "failed" : m.Status == MoveStatus.MediumLost ? "medlost" : m.Status == MoveStatus.Unreachable ? "unreach" : null;
        foreach (var k in HoldKinds) if (k != hk) CloseKind(st, k, "status", id, ref u);
        if (hk != null && _tick - st.StatusSince >= HoldTicks && !st.Open.ContainsKey(hk) && !inside) OpenEp(st, hk, id, in u, "");
        if (m.Status == MoveStatus.Unreachable) { st.WasUnreach = true; if (st.Open.TryGetValue("unreach", out var ue)) ue.Extra = "ctr" + u.NavFailedCounter + "_hp" + u.Health; }

        // stranded on an unusable node
        int node = _land.Grid.Metrics.NodeOf(p);
        bool usable = _land.Grid.IsUsable(node) || (_land.Grid.FlagsOf(node) & NavNodeFlags.Structure) != 0;
        if (!usable && !inside && !offFeet && !m.IsMoving && m.Status != MoveStatus.Unreachable)
        {
            if (st.StrandSince < 0) st.StrandSince = _tick;
            if (_tick - st.StrandSince >= HoldTicks && !st.Open.ContainsKey("stranded")) OpenEp(st, "stranded", id, in u, "");
        }
        else { st.StrandSince = -1; CloseKind(st, "stranded", "ok", id, ref u); }

        if (st.Open.ContainsKey("failloop") && (st.Fails.Count == 0 || _tick - LastOf(st.Fails) > LoopTicks)) CloseKind(st, "failloop", "quiet", id, ref u);
    }

    static long LastOf(Queue<long> q) { long l = 0; foreach (var v in q) l = v; return l; }

    void OpenEp(S st, string kind, EntityId id, in UnitData u, string extra)
    {
        var p = u.Transform.Position;
        long back = kind == "frozen" ? FrozenTicks : kind == "noprog" ? NoProgTicks : kind == "failloop" ? 0 : HoldTicks;
        st.Open[kind] = new Ep
        {
            Kind = kind, Start = _tick - back, X = p.UnitsX >> 9, Z = p.UnitsZ >> 9,
            Act = ActivityKinds.NameOf(u.Activity.Kind) + ":" + u.Activity.Step, Status = (int)u.Movement.Status,
            F0 = (int)_land.Grid.FlagsOf(_land.Grid.Metrics.NodeOf(p)), Gx = u.Movement.Goal.UnitsX >> 9, Gz = u.Movement.Goal.UnitsZ >> 9, Dist = _w.Map.Metrics.DistanceUnits(p, u.Movement.Goal), Extra = extra,
        };
        Count("open." + kind);
    }

    void CloseKind(S st, string kind, string why, EntityId id, ref UnitData u)
    {
        if (!st.Open.TryGetValue(kind, out var ep)) return;
        st.Open.Remove(kind);
        Write(ep, why, id, true, in u);
    }

    void CloseAll(S st, string why, EntityId id)
    {
        bool alive = id.Kind == EntityKind.Unit && _w.Entities.Units.IsAlive(id);
        foreach (var ep in st.Open.Values)
        {
            if (alive) { ref UnitData u = ref _w.Entities.Units.Get(id); Write(ep, why, id, true, in u); }
            else Write(ep, why, id, false, default);
        }

        st.Open.Clear();
    }

    int Slope(int cx, int cz)
    {
        var h = _w.Map.Heights; int n = _w.Map.Metrics.CellsPerSide, mask = n - 1;
        int a = h[cx & mask, cz & mask], b = h[(cx + 1) & mask, cz & mask], c = h[cx & mask, (cz + 1) & mask], d = h[(cx + 1) & mask, (cz + 1) & mask];
        return Math.Max(Math.Max(a, b), Math.Max(c, d)) - Math.Min(Math.Min(a, b), Math.Min(c, d));
    }

    void Write(Ep ep, string why, EntityId id, bool has, in UnitData u)
    {
        string unit = "", owner = "", form = "", step = "";
        int repath = -1, ctr = -1, hp = -1, flags = -1, gflags = -1, conn = -1, dist1 = -1;
        if (has)
        {
            unit = UnitName(u.Definition.Value); owner = u.Owner.Raw.ToString(Inv); repath = u.Movement.RepathCount; ctr = u.NavFailedCounter; hp = u.Health;
            form = u.Movement.Formation != 0 ? "1" : "0"; step = u.Activity.Step.ToString(Inv);
            int node = _land.Grid.Metrics.NodeOf(u.Transform.Position);
            int gnode = _land.Grid.Metrics.NodeOf(u.Movement.Goal);
            flags = (int)_land.Grid.FlagsOf(node); gflags = (int)_land.Grid.FlagsOf(gnode);
            int ra = _land.Regions.RegionOf(node), rb = _land.Regions.RegionOf(gnode);
            conn = ra > 0 && rb > 0 ? (ra == rb ? 1 : 0) : (ra <= 0 ? 8 : 9);
            dist1 = _w.Map.Metrics.DistanceUnits(u.Transform.Position, u.Movement.Goal);
        }

        double dur = (_tick - ep.Start) / (double)Tps;
        _out.WriteLine(string.Join(",", ep.Kind, ep.Start.ToString(Inv), dur.ToString("F1", Inv), why, unit, id.Raw.ToString(Inv), owner, ep.Act, step, ep.Status,
            ep.X, ep.Z, ep.F0, flags, Slope(ep.X, ep.Z), ep.Gx, ep.Gz, ep.Dist, dist1, ep.Walked, repath, ctr, hp, conn, gflags, form, ep.Extra));
        Count("ep." + ep.Kind + "." + why);
    }

    void LogFail(in SimEvent e, in UnitData u)
    {
        var nm = _land.Grid.Metrics; var g = _land.Grid;
        var p = Populous.Simulation.Terrain.ShoreLand.ShiftInland(_w.Map, u.Transform.Position);
        int node = nm.NodeOf(p);
        int nudge = _land.NearestUsable(node, 4);
        var m = u.Movement;
        var goalAt = m.GoalUnreached ? m.RequestedGoal : m.Goal;
        int gnode = nm.NodeOf(goalAt);
        int rs = _land.Regions.RegionOf(nudge >= 0 ? nudge : node), rg = _land.Regions.RegionOf(gnode);
        int conn = rs > 0 && rg > 0 ? (rs == rg ? 1 : 0) : -1;
        bool cached = _land.Failed.Contains(node, gnode, _tick);
        _fails.WriteLine(string.Join(",", _tick, e.B, UnitName(u.Definition.Value), u.Owner.Raw, ActivityKinds.NameOf(u.Activity.Kind) + ":" + u.Activity.Step,
            u.Transform.Position.UnitsX >> 9, u.Transform.Position.UnitsZ >> 9, g.IsUsable(nm.NodeOf(u.Transform.Position)) ? 1 : 0, (int)g.FlagsOf(nm.NodeOf(u.Transform.Position)), nudge >= 0 ? 1 : 0,
            m.Goal.UnitsX >> 9, m.Goal.UnitsZ >> 9, g.IsUsable(gnode) ? 1 : 0, (int)g.FlagsOf(gnode), m.RequestedGoal.UnitsX >> 9, m.RequestedGoal.UnitsZ >> 9, m.GoalUnreached ? 1 : 0,
            rs, rg, conn, cached ? 1 : 0, _w.Map.Metrics.DistanceUnits(u.Transform.Position, goalAt), m.RepathCount, m.Route.IsNone ? 1 : 0));
    }

    public void Finish(string dir)
    {
        _fails.Dispose();
        foreach (var kv in _s)
        {
            EntityId.TryFromRaw(kv.Key, out var id);
            CloseAll(kv.Value, "open", id);
        }

        _out.Dispose();
        using var c = new StreamWriter(Path.Combine(dir, "nav_counters.csv"));
        c.WriteLine("key,n");
        var keys = new List<string>(_c.Keys); keys.Sort(StringComparer.Ordinal);
        foreach (var k in keys) c.WriteLine(k + "," + _c[k].ToString(Inv));
    }
}
