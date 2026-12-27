// IncidentProbe: read-only live detectors the recorder's tables cannot show afterwards. Writes incidents.csv (one row per
// incident: tick, kind, tribe, subject, x, z, value, detail) and buildings.csv (every building every 5 min and at the end,
// for the layout detectors of league/detect.py). Never changes the match: the hashes equal an unprobed run.
// Kinds: mana_wasted (mana lost with every charge full, one row per minute that wasted any, value = mana),
// charge_unused (a spell held >= 1 charge for 10 min without a cast, value = charges), vehicle_stuck (moving vehicle whose
// distance to its goal did not shrink by a cell in 60 s), vehicle_waiting (riders on a vehicle that has not moved for 60 s),
// surrendered (value = own people x100 / strongest enemy's people at that moment), exception (written by Program).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.AI;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Timing;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Movement;
using Populous.Simulation.Spells;

sealed class IncidentProbe
{
    const int Tps = TickRate.DefaultTicksPerSecond;
    const int VehicleEvery = 2 * Tps;
    const int VehicleWindow = 60 * Tps;
    const int ChargeUnusedTicks = 10 * 60 * Tps;
    const int BuildingsEvery = 5 * 60 * Tps;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    readonly Match _match;
    readonly IWorldView _view;
    readonly AiSystem _ai;
    readonly StreamWriter _out, _buildings;
    readonly int _cells, _spells;
    readonly string[] _spellIds, _buildingIds;
    readonly long[] _wastedThisMinute = new long[TribeId.MaxTribes + 1];
    readonly long[,] _heldSince, _castsAt;
    readonly bool[,] _reported;
    readonly bool[] _surrendered;
    readonly Dictionary<ulong, VehicleWatch> _vehicles = new Dictionary<ulong, VehicleWatch>(); // by entity id: a reused slot starts fresh

    sealed class VehicleWatch { public long Since, Seen; public int Best = int.MaxValue; public int Lx, Lz, Gx = int.MinValue, Gz; public long StillSince; public bool StuckSent, WaitSent; }

    public IncidentProbe(Match match, AiSystem ai, string dir)
    {
        _match = match;
        _view = match.View;
        _ai = ai;
        _cells = _view.Map.Metrics.CellsPerSide;
        _spells = _view.Spells.SpellCount;
        var src = _view.Definitions.Source;
        _spellIds = new string[Math.Max(_spells, 1)];
        for (int i = 0; i < src.Spells.Count; i++)
        {
            int idx = _view.Spells.IndexOf(src.Spells[i].Id);
            if (idx >= 0 && idx < _spellIds.Length) _spellIds[idx] = src.Spells[i].Id;
        }

        _buildingIds = new string[src.Buildings.Count];
        for (int i = 0; i < _buildingIds.Length; i++) _buildingIds[i] = src.Buildings[i].Id;
        _heldSince = new long[TribeId.MaxTribes + 1, Math.Max(_spells, 1)];
        _castsAt = new long[TribeId.MaxTribes + 1, Math.Max(_spells, 1)];
        _reported = new bool[TribeId.MaxTribes + 1, Math.Max(_spells, 1)];
        for (int t = 0; t <= TribeId.MaxTribes; t++)
            for (int s = 0; s < _spells; s++) { _heldSince[t, s] = -1; _castsAt[t, s] = -1; }
        _surrendered = new bool[ai.Count];
        _out = new StreamWriter(Path.Combine(dir, "incidents.csv"), false, new UTF8Encoding(false), 1 << 16);
        _out.WriteLine("tick,kind,tribe,subject,x,z,value,detail");
        _buildings = new StreamWriter(Path.Combine(dir, "buildings.csv"), false, new UTF8Encoding(false), 1 << 16);
        _buildings.WriteLine("tick,owner,type,phase,x,z,damage,on_fire");
    }

    /// <summary>Writes one incident row (also used by Program for exceptions).</summary>
    public void Write(long tick, string kind, int tribe, string subject, int x, int z, long value, string detail) =>
        _out.WriteLine(string.Join(",", tick.ToString(Inv), kind, tribe.ToString(Inv), subject ?? "", x.ToString(Inv), z.ToString(Inv),
            value.ToString(Inv), (detail ?? "").Replace(',', ';').Replace('\n', ' ')));

    public void OnTick()
    {
        long tick = _view.Tick;
        ReadEvents(tick);
        if (tick % (60 * Tps) == 0) FlushWaste(tick);
        if (tick % Tps == 0) { WatchCharges(tick); WatchSurrender(tick); }
        if (tick % VehicleEvery == 0) { WatchVehicles(tick); Prune(tick); }
        if (tick % BuildingsEvery == 0) DumpBuildings(tick);
    }

    public void Finish()
    {
        long tick = _view.Tick;
        FlushWaste(tick);
        DumpBuildings(tick);
        _out.Flush(); _out.Dispose();
        _buildings.Flush(); _buildings.Dispose();
    }

    void ReadEvents(long tick)
    {
        var span = _match.Events.Events;
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly SimEvent e = ref span[i];
            if (e.Kind == SpellCharging.Wasted && e.A >= 0 && e.A <= TribeId.MaxTribes) _wastedThisMinute[e.A] += e.B;
        }
    }

    void FlushWaste(long tick)
    {
        for (int t = 0; t <= TribeId.MaxTribes; t++)
        {
            if (_wastedThisMinute[t] <= 0) continue;
            Write(tick, "mana_wasted", t, "", -1, -1, _wastedThisMinute[t], "every charge full");
            _wastedThisMinute[t] = 0;
        }
    }

    void WatchCharges(long tick)
    {
        for (int i = 0; i < _ai.Count; i++)
        {
            TribeId tribe = _ai.At(i).Tribe;
            int raw = tribe.Raw;
            for (int s = 0; s < _spells; s++)
            {
                ref readonly TribeSpellState st = ref _view.Spells.State(tribe, s);
                if (st.CastCount != _castsAt[raw, s]) { _castsAt[raw, s] = st.CastCount; _heldSince[raw, s] = st.Shots > 0 ? tick : -1; _reported[raw, s] = false; continue; }
                if (st.Shots <= 0) { _heldSince[raw, s] = -1; _reported[raw, s] = false; continue; }
                if (_heldSince[raw, s] < 0) _heldSince[raw, s] = tick;
                if (!_reported[raw, s] && tick - _heldSince[raw, s] >= ChargeUnusedTicks)
                {
                    _reported[raw, s] = true;
                    Write(tick, "charge_unused", raw, _spellIds[s], -1, -1, st.Shots, "held 10 min without a cast");
                }
            }
        }
    }

    void WatchSurrender(long tick)
    {
        for (int i = 0; i < _ai.Count; i++)
        {
            TribeAi ai = _ai.At(i);
            if (_surrendered[i] || !ai.StrategyState.Surrendered) continue;
            _surrendered[i] = true;
            int own = _view.Tribes[ai.Tribe].People, strongest = 0; // any other AI tribe, allies too (the league plays 1v1)
            for (int j = 0; j < _ai.Count; j++)
                if (j != i) strongest = Math.Max(strongest, _view.Tribes[_ai.At(j).Tribe].People);
            Write(tick, "surrendered", ai.Tribe.Raw, "", -1, -1, strongest > 0 ? own * 100L / strongest : 0, "own people x100 / strongest enemy");
        }
    }

    void WatchVehicles(long tick)
    {
        var vehicles = _view.Entities.Vehicles;
        for (int s = 0; s < vehicles.HighWater; s++)
        {
            if (!vehicles.IsAliveSlot(s)) continue;
            ulong id = vehicles.IdAt(s).Raw;
            ref readonly VehicleData v = ref vehicles.Read(s);
            int x = v.Transform.Position.RawX >> MapMetrics.SubUnitsPerCellShift, z = v.Transform.Position.RawZ >> MapMetrics.SubUnitsPerCellShift;
            if (!_vehicles.TryGetValue(id, out VehicleWatch w)) { _vehicles[id] = w = new VehicleWatch { Since = tick, Lx = x, Lz = z, StillSince = tick }; }
            w.Seen = tick;
            bool moving = v.Movement.Status != MoveStatus.Idle;
            if (moving)
            {
                int gx = v.Movement.Goal.RawX >> MapMetrics.SubUnitsPerCellShift, gz = v.Movement.Goal.RawZ >> MapMetrics.SubUnitsPerCellShift;
                if (gx != w.Gx || gz != w.Gz) { w.Gx = gx; w.Gz = gz; w.Best = int.MaxValue; w.Since = tick; w.StuckSent = false; } // a new goal starts over
                int d = Dist(x, z, gx, gz);
                if (d < w.Best) { w.Best = d; w.Since = tick; w.StuckSent = false; }
                else if (!w.StuckSent && d > 1 && tick - w.Since >= VehicleWindow)
                {
                    w.StuckSent = true;
                    Write(tick, "vehicle_stuck", v.Owner.Raw, VehicleName(v), x, z, d, "goal " + gx + " " + gz + " riders " + v.Riders);
                }
            }
            else { w.Best = int.MaxValue; w.Since = tick; w.Gx = int.MinValue; }

            if (x != w.Lx || z != w.Lz || v.Riders == 0) { w.Lx = x; w.Lz = z; w.StillSince = tick; w.WaitSent = false; }
            else if (!w.WaitSent && tick - w.StillSince >= VehicleWindow)
            {
                w.WaitSent = true;
                Write(tick, "vehicle_waiting", v.Owner.Raw, VehicleName(v), x, z, v.Riders, "riders on a vehicle still for 60 s");
            }
        }
    }

    // Forget vehicles not seen this sample (destroyed), so the map stays small.
    void Prune(long tick)
    {
        _gone.Clear();
        foreach (var kv in _vehicles) if (kv.Value.Seen != tick) _gone.Add(kv.Key);
        foreach (ulong id in _gone) _vehicles.Remove(id);
    }

    readonly List<ulong> _gone = new List<ulong>();

    string VehicleName(in VehicleData v)
    {
        var src = _view.Definitions.Source.Vehicles;
        return v.Definition.Value >= 0 && v.Definition.Value < src.Count ? src[v.Definition.Value].Id : "vehicle";
    }

    void DumpBuildings(long tick)
    {
        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner.Raw == 0 || b.Definition.Value < 0 || b.Definition.Value >= _buildingIds.Length) continue;
            _buildings.WriteLine(string.Join(",", tick.ToString(Inv), b.Owner.Raw.ToString(Inv), _buildingIds[b.Definition.Value], b.Phase.ToString(),
                (b.Transform.Position.RawX >> MapMetrics.SubUnitsPerCellShift).ToString(Inv), (b.Transform.Position.RawZ >> MapMetrics.SubUnitsPerCellShift).ToString(Inv),
                b.DamageMeter.ToString(Inv), b.OnFire ? "1" : "0"));
        }
    }

    int Dist(int ax, int az, int bx, int bz)
    {
        int dx = Math.Abs(ax - bx) % _cells, dz = Math.Abs(az - bz) % _cells;
        dx = Math.Min(dx, _cells - dx); dz = Math.Min(dz, _cells - dz);
        return Math.Max(dx, dz);
    }
}
