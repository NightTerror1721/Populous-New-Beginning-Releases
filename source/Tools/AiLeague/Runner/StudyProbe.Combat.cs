// StudyProbe, second half: who hits whom and with what (events), the squads, the casts and the visits to enemy land.
// A hit is credited to the striker or shooter of the same tick (by its duty, or "tower" when it shoots from one); without one,
// to the last cast of that tribe still at work near the victim (its spell); otherwise to "other".
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Populous.AI.Claims;
using Populous.AI.Operations;
using Populous.AI.Roster;
using Populous.AI.Squads;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Spells;

sealed partial class StudyProbe
{
    const int NearCells = 6;                       // "near" a cast
    const int AttackCastCells = 14;                // a cast this near a squad or its target belongs to that attack
    const int AnswerCells = 14;                    // defenders, posts and towers this near an incursion could answer it
    const int IncursionQuiet = 20 * Tps;           // a visit ends when no enemy soldier has been there for this long
    const int StrikeLag = 8;                       // ticks: a shot's impact effect hurts a turn or two after the hit is told
    const int CastLife = 45 * Tps;                 // how long a cast's effect is followed, unless SpellReach says otherwise

    /// <summary>Seconds and cells within which harm of the caster's tribe is put down to the spell; 0 cells = harms nobody.</summary>
    static (int Seconds, int Cells) SpellReach(string spell)
    {
        switch (spell)
        {
            case "blast": return (6, 7);
            case "lightning": return (6, 5);
            case "convert": return (10, 9);
            case "insect-plague": return (45, 14);
            case "whirlwind": return (40, 14);
            case "swamp": return (120, 6);
            case "hypnotism": return (60, 14);
            case "firestorm": return (30, 11);
            case "earthquake": return (45, 14);
            case "erosion": return (60, 11);
            case "volcano": return (120, 15);
            case "angel-of-death": return (180, 24);
            case "flatten": return (30, 8);
            case "land-bridge": return (20, 5);
            default: return (0, 0);
        }
    }

    static readonly string[] AttackSpells = { "blast", "lightning", "insect-plague", "whirlwind", "swamp", "hypnotism", "firestorm", "earthquake", "erosion", "volcano", "angel-of-death" };

    sealed class CastInfo
    {
        public long Tick, Until; public T By; public string Spell, Zone, Duty; public int Cell, Reach, Enemies, Own, Wild, Buildings, Hits, OwnHits, Kills, Converts, Razed; public long Damage;
        public bool Tower, OnRaid; public uint Squad;
    }

    sealed class Raid
    {
        public uint Task; public T By; public int[] Launch, Engage; public long LaunchTick = -1, EngageTick = -1; public string Role, Mode, Target; public int Enemy;
        public double Distance; public int Seen; public HashSet<ulong> Rode = new HashSet<ulong>(), Bridged = new HashSet<ulong>();
        public int InEnemyLand, WithShaman, Defenders = -1, Towers = -1, Centre = -1, TargetCell = -1; public Dictionary<string, int> Casts = new Dictionary<string, int>();
        public SquadState State;
    }

    sealed class Incursion
    {
        public T By, On; public long Start, Last; public int Cell, Now, Max; public int[] Kinds = new int[6], MaxKinds = new int[6]; public bool Rode, Bridged; public double Nearest = 9999;
        public int ByDeaths, OnDeaths, ByLost, OnLost, Razed; public Dictionary<string, int> CastsBy = new Dictionary<string, int>(), CastsOn = new Dictionary<string, int>(), Kills = new Dictionary<string, int>();
        public long Contact = -1; public string ContactBy = ""; public int Soldiers, Close, Posts, Towers; public Dictionary<string, int> Duties = new Dictionary<string, int>();
    }

    readonly List<CastInfo> _casts = new List<CastInfo>();
    readonly Dictionary<long, Raid> _raids = new Dictionary<long, Raid>();              // by tribe and task
    readonly List<long> _gone = new List<long>();
    readonly Incursion[,] _in = new Incursion[MaxRaw + 1, MaxRaw + 1];                  // attacker, defender
    readonly byte[] _friends = new byte[MaxRaw + 1];                                    // own bit and the allies'
    readonly Dictionary<long, (long By, long Tick)> _struck = new Dictionary<long, (long, long)>(); // victim -> last striker or shooter
    readonly Dictionary<long, (string By, long Tick, CastInfo Cast, int Source)> _lastHit = new Dictionary<long, (string, long, CastInfo, int)>();
    StreamWriter _attacksOut, _castsOut, _incursionsOut;

    void OpenCombat()
    {
        const string split = "brave,soldier,preacher,shaman,spy,other,warrior,firewarrior";
        _attacksOut = W("study_attacks.csv", "tribe,task,role,mode,enemy,launch,engage," + string.Join(",", split.Split(',').Select(s => "l_" + s)) + "," + string.Join(",", split.Split(',').Select(s => "e_" + s))
            + ",distance,target,rode,bridged,s_enemy_land,s_shaman,defenders,towers,casts");
        _castsOut = W("study_casts.csv", "tick,tribe,spell,x,z,zone,duty,in_tower,squad,near_enemies,near_own,near_wild,near_enemy_buildings,hits,damage,kills,converts,razed,own_hits");
        _incursionsOut = W("study_incursions.csv", "attacker,defender,start,dur_s,max,max_warrior_fire,max_preacher,max_shaman,rode,bridged,nearest_centre,a_deaths,d_deaths,a_converted,d_converted,razed,a_casts,d_casts,contact_s,contact_by,kills_by,d_soldiers,d_close,d_posts,d_towers,duties");
        foreach (T t in _tribes)
        {
            _friends[t.Raw] = t.Bit;
            foreach (T o in _tribes) if (o != t && _view.Relations.IsAllied(t.Tribe, o.Tribe)) _friends[t.Raw] |= o.Bit;
        }
    }

    void CloseCombat()
    {
        foreach (Raid r in _raids.Values) WriteRaid(r);
        _attacksOut.Dispose();
        _castsOut.Dispose();
        _incursionsOut.Dispose();
    }

    static void Up(Dictionary<string, int> d, string key, int n = 1) { d.TryGetValue(key, out int v); d[key] = v + n; }

    static string Join(Dictionary<string, int> d) => string.Join("|", d.Select(kv => kv.Key + ":" + kv.Value));

    bool TryUnit(long raw, out UnitData data)
    {
        data = default;
        if (!EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id) || id.Kind != EntityKind.Unit || !_view.Entities.Units.TryRead(id, out int slot)) return false;
        data = _view.Entities.Units.Read(slot);
        return true;
    }

    string UnitName(in UnitData u) => u.Definition.Value >= 0 && u.Definition.Value < _unitIds.Length ? _unitIds[u.Definition.Value] : "unit";

    // ---------- events ----------
    void ReadEvents()
    {
        var span = _match.Events.Events;
        if (span.Length == 0) return;
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly SimEvent e = ref span[i];
            if (e.Kind == CombatEvents.ShotHit) _struck[e.B] = (e.A, _tick);
            else if (e.Kind == CombatEvents.FightStrike)
            {
                _struck[e.B] = (e.A, _tick);
                if (!_struck.TryGetValue(e.A, out var back) || back.Tick < _tick) _struck[e.A] = (e.B, _tick); // the struck one hits back in the same blow (MeleeHit)
            }
            else if (e.Kind == Casting.Cast) OnCast(e);
        }

        for (int i = 0; i < span.Length; i++)
        {
            ref readonly SimEvent e = ref span[i];
            var k = e.Kind;
            if (k == EffectEvents.UnitDamaged) OnDamaged(e);
            else if (k == EffectEvents.UnitDied) OnDied(e);
            else if (k == EffectEvents.UnitConverted) OnConverted(e);
            else if (k == SimEventKinds.BuildingDestroyed) OnRazed(BuildingDestroyedEvent.Read(e));
            else if (k == SimEventKinds.BuildingPlaced || k == SimEventKinds.BuildingStarted || k == SimEventKinds.BuildingCompleted)
            {
                if (EntityId.TryFromRaw(unchecked((ulong)e.A), out EntityId id) && _view.Entities.Buildings.TryRead(id, out int slot)) Visible(_byRaw[_view.Entities.Buildings.Read(slot).Owner.Raw]);
            }
            else if (k == CombatEvents.UnitTrained && TryUnit(e.A, out var u)) Visible(_byRaw[u.Owner.Raw]);
        }
    }

    string StrikerName(long raw, out T by)
    {
        by = null;
        if (!TryUnit(raw, out var u)) return "other";
        by = _byRaw[u.Owner.Raw];
        if (by == null) return "wild";
        if (u.InBuilding) return "tower";
        EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id);
        return _duties[DutyOf(id, by)];
    }

    CastInfo CastBehind(int source, int cell, Func<string, bool> which = null)
    {
        for (int i = _casts.Count - 1; i >= 0; i--)
        {
            CastInfo c = _casts[i];
            if (c.By.Raw == source && c.Reach > 0 && _tick <= c.Until && (which == null || which(c.Spell)) && Dist2(c.Cell, cell) <= c.Reach * c.Reach) return c;
        }

        return null;
    }

    void OnDamaged(in SimEvent e)
    {
        int source = (int)e.C;
        if (source <= 0 || source > MaxRaw || !TryUnit(e.A, out var u)) return;
        T by = _byRaw[source], on = _byRaw[u.Owner.Raw];
        if (by == null) return;
        int cell = CellIndex(u.Transform.Position);
        CastInfo cast = null;
        string name;
        if (_struck.TryGetValue(e.A, out var hand) && _tick - hand.Tick <= StrikeLag) name = StrikerName(hand.By, out _);
        else
        {
            cast = CastBehind(source, cell);
            name = cast != null ? "spell-" + cast.Spell
                : _lastHit.TryGetValue(e.A, out var before) && before.Source == source && _tick - before.Tick <= 10 * Tps ? before.By : "other"; // the fall after a push
        }

        if (cast != null)
        {
            if (on == by) cast.OwnHits++; else { cast.Hits++; cast.Damage += e.B; }
        }

        if (on == by) return;
        _lastHit[e.A] = (name, _tick, cast, source);
        by.Add("dmg:" + name, e.B);
        Visible(by);
        if (on == null) return;
        Visible(on);
        // The first answer of the defender: harm done to a visitor on its own land.
        Incursion v = _in[on.Raw, by.Raw];
        if (v != null && v.Contact < 0 && (_land[cell] & by.Bit) != 0) { v.Contact = _tick; v.ContactBy = name; }
    }

    void OnDied(in SimEvent e)
    {
        if (!TryUnit(e.A, out var u)) return;
        T on = _byRaw[u.Owner.Raw], by = e.C > 0 && e.C <= MaxRaw ? _byRaw[e.C] : null;
        string name = "none";
        if (_lastHit.TryGetValue(e.A, out var hit) && _tick - hit.Tick <= 30 * Tps) name = hit.By;
        else if (by != null && on != by)
        {
            hit.Cast = CastBehind(by.Raw, CellIndex(u.Transform.Position));
            if (hit.Cast != null) name = "spell-" + hit.Cast.Spell; else name = "other";
        }

        _lastHit.Remove(e.A);
        _struck.Remove(e.A);
        string victim = UnitName(u);
        if (on != null) on.Add("lost:" + name + ":" + victim + ":" + e.B);
        if (by == null || by == on) return;
        if (hit.Cast != null) hit.Cast.Kills++;
        by.Add("kill:" + name + ":" + victim + ":" + Zone(by, CellIndex(u.Transform.Position)));
        if (on == null) return;
        Incursion a = _in[by.Raw, on.Raw], d = _in[on.Raw, by.Raw];
        if (a != null) a.OnDeaths++;
        if (d != null) { d.ByDeaths++; Up(d.Kills, name); }
    }

    void OnConverted(in SimEvent e)
    {
        if (e.C <= 0 || e.C > MaxRaw || _byRaw[e.C] == null || !TryUnit(e.A, out var u)) return;
        T by = _byRaw[e.C], on = e.B > 0 && e.B <= MaxRaw ? _byRaw[e.B] : null;
        CastInfo cast = CastBehind(by.Raw, CellIndex(u.Transform.Position), s => s == "convert" || s == "hypnotism");
        if (cast != null) cast.Converts++;
        by.Add("conv:" + (cast != null ? "spell-" + cast.Spell : "preacher") + ":" + (on == null ? "wild" : "enemy"));
        if (on == null) return;
        Incursion a = _in[by.Raw, on.Raw], d = _in[on.Raw, by.Raw];
        if (a != null) a.OnLost++;
        if (d != null) { d.ByLost++; Up(d.Kills, cast != null ? "spell-" + cast.Spell : "preacher"); }
    }

    static bool RazesBuildings(string s) => s == "lightning" || s == "whirlwind" || s == "firestorm" || s == "earthquake" || s == "erosion" || s == "volcano" || s == "flatten" || s == "land-bridge" || s == "angel-of-death";

    void OnRazed(in BuildingDestroyedEvent b)
    {
        T on = _byRaw[b.Owner.Raw];
        if (on == null) return;
        int cell = (b.Anchor.X & _mask) + (b.Anchor.Z & _mask) * _cells;
        CastInfo cast = null;
        foreach (T t in _tribes) if (t != on && (cast = CastBehind(t.Raw, cell, RazesBuildings)) != null) break;
        T by = cast?.By;
        if (by == null)
        {
            // Nobody signs a razed building: the tribe with a raid or a visit on that land did it.
            foreach (T t in _tribes) if (_in[t.Raw, on.Raw] != null && (by == null || _in[t.Raw, on.Raw].Now > _in[by.Raw, on.Raw].Now)) by = t;
        }

        string name = _buildingIds[b.Definition.Value];
        on.Add("lost_building:" + (cast != null ? "spell-" + cast.Spell : by != null ? "units" : "own-" + b.Cause) + ":" + name);
        if (by == null) return;
        if (cast != null) cast.Razed++;
        by.Add("razed:" + (cast != null ? "spell-" + cast.Spell : "units") + ":" + name);
        if (_in[by.Raw, on.Raw] != null) _in[by.Raw, on.Raw].Razed++;
    }

    // ---------- casts ----------
    void OnCast(in SimEvent e)
    {
        T by = e.A > 0 && e.A <= MaxRaw ? _byRaw[e.A] : null;
        if (by == null || e.B < 0 || e.B >= _spells) return;
        Visible(by);
        int cell = ((int)(e.C >> MapMetrics.SubUnitsPerCellShift) & _mask) + ((int)(e.D >> MapMetrics.SubUnitsPerCellShift) & _mask) * _cells;
        string spell = _spellIds[e.B];
        (int seconds, int reach) = SpellReach(spell);
        var c = new CastInfo { Tick = _tick, Until = _tick + seconds * Tps, By = by, Spell = spell, Cell = cell, Reach = reach, Zone = Zone(by, cell), Duty = "none" };
        EntityId shaman = _view.ShamanLife.ShamanOf(by.Tribe);
        if (!shaman.IsNone && _view.Entities.Units.TryRead(shaman, out int slot))
        {
            c.Duty = _duties[DutyOf(shaman, by)];
            c.Tower = _view.Entities.Units.Read(slot).InBuilding;
        }

        var units = _view.Entities.Units;
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly UnitData u = ref units.Read(s);
            if (!IsAlive(u) || Dist2(CellIndex(u.Transform.Position), cell) > NearCells * NearCells) continue;
            if (u.Owner.Raw == 0) c.Wild++;
            else if (((1 << (u.Owner.Raw - 1)) & _friends[by.Raw]) != 0) c.Own++;
            else c.Enemies++;
        }

        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner.Raw == 0 || ((1 << (b.Owner.Raw - 1)) & _friends[by.Raw]) != 0) continue;
            if (Dist2(CellIndex(b.Transform.Position), cell) <= NearCells * NearCells) c.Buildings++;
        }

        foreach (Raid r in _raids.Values)
        {
            if (r.By != by || r.LaunchTick < 0 || r.Centre < 0) continue;
            if (Dist2(r.Centre, cell) > AttackCastCells * AttackCastCells && (r.TargetCell < 0 || r.State != SquadState.Engage || Dist2(r.TargetCell, cell) > AttackCastCells * AttackCastCells)) continue;
            Up(r.Casts, spell);
            c.Squad = r.Task;
            break;
        }

        foreach (T o in _tribes)
        {
            if (o == by) continue;
            if (_in[by.Raw, o.Raw] != null && (_land[cell] & o.Bit) != 0) Up(_in[by.Raw, o.Raw].CastsBy, spell);
            if (_in[o.Raw, by.Raw] != null && (_land[cell] & by.Bit) != 0) Up(_in[o.Raw, by.Raw].CastsOn, spell);
        }

        _casts.Add(c);
    }

    void CloseCasts(bool all)
    {
        int keep = 0;
        for (int i = 0; i < _casts.Count; i++)
        {
            CastInfo c = _casts[i];
            if (!all && _tick <= Math.Max(c.Until, c.Tick + CastLife)) { _casts[keep++] = c; continue; }
            _castsOut.WriteLine(string.Join(",", c.Tick, c.By.Raw, c.Spell, c.Cell & _mask, c.Cell / _cells, c.Zone, c.Duty, c.Tower ? 1 : 0, c.Squad, c.Enemies, c.Own, c.Wild, c.Buildings,
                c.Hits, c.Damage, c.Kills, c.Converts, c.Razed, c.OwnHits));
        }

        _casts.RemoveRange(keep, _casts.Count - keep);
    }

    // The shaman's second: what holds her, on whose land, and whether a charged attack spell had something in range.
    void SampleShaman(T t)
    {
        EntityId id = _view.ShamanLife.ShamanOf(t.Tribe);
        if (id.IsNone || !_view.Entities.Units.TryRead(id, out int slot) || !IsAlive(_view.Entities.Units.Read(slot))) { t.Add("sh:dead"); return; }
        ref readonly UnitData her = ref _view.Entities.Units.Read(slot);
        int cell = CellIndex(her.Transform.Position);
        string duty = _duties[DutyOf(id, t)], zone = Zone(t, cell);
        t.Add("sh:" + duty + ":" + zone);
        if (_tick % (2 * Tps) != 0) return;
        bool any = false;
        foreach (string spell in AttackSpells)
        {
            int s = _view.Spells.IndexOf(spell);
            if (s < 0 || _view.Spells.State(t.Tribe, s).Shots <= 0) continue;
            if (!SpellRange.TryOf(_view, t.Tribe, s, out WorldCoord centre, out int range)) continue;
            if (EnemiesIn(t, centre, range) < 3) continue;
            t.Add("opp:" + spell, 2);
            any = true;
        }

        if (any) t.Add("opp_by:" + duty + ":" + zone, 2);
    }

    int EnemiesIn(T t, WorldCoord centre, int range)
    {
        int n = 0;
        var units = _view.Entities.Units;
        for (int s = 0; s < units.HighWater; s++)
        {
            if (!units.IsAliveSlot(s)) continue;
            ref readonly UnitData u = ref units.Read(s);
            if (u.Owner.Raw == 0 || ((1 << (u.Owner.Raw - 1)) & _friends[t.Raw]) != 0 || !IsAlive(u) || u.InBuilding) continue;
            if (SpellRange.Contains(_view.Map.Metrics, centre, range, u.Transform.Position) && _view.Visibility.IsShown(t.Tribe, CellIndex(u.Transform.Position)) && ++n >= 3) return n;
        }

        return n;
    }

    // ---------- squads ----------
    void SampleSquads()
    {
        foreach (T t in _tribes)
        {
            var squads = t.Ai.Squads;
            for (int s = 0; s < SquadStore.Capacity; s++)
            {
                if (!squads.IsUsed(s)) continue;
                ref Squad q = ref squads.At(s);
                long key = ((long)t.Raw << 32) | q.Task.Value;
                if (!_raids.TryGetValue(key, out Raid r)) _raids[key] = r = new Raid { Task = q.Task.Value, By = t };
                r.Role = q.Role.ToString();
                r.Mode = q.Mode.ToString();
                r.Enemy = q.Enemy.Raw;
                r.State = q.State;
                r.Seen = (int)(_tick / Tps);
                bool out_ = q.State != SquadState.Gather && q.State != SquadState.Done && q.State != SquadState.Hold;
                if (out_) { SampleRaid(t, r, q); if (r.Role != "Guard" && r.Role != "Defence") Visible(t); }
            }
        }

        _gone.Clear();
        foreach (var kv in _raids) if (kv.Value.Seen < _tick / Tps - 5) _gone.Add(kv.Key);
        foreach (long key in _gone) { WriteRaid(_raids[key]); _raids.Remove(key); }
    }

    void SampleRaid(T t, Raid r, in Squad q)
    {
        var owner = ClaimOwner.ForTask(q.Task);
        var kinds = new int[8];
        int n = 0, first = -1, sx = 0, sz = 0;
        bool enemyLand = false;
        var units = t.Ai.Units;
        for (int i = 0; i < units.Count; i++)
        {
            ref readonly OwnUnit u = ref units.At(i);
            if (t.Ai.Claims.OwnerOf(u.Id) != owner || !_view.Entities.Units.TryRead(u.Id, out int slot)) continue;
            ref readonly Track k = ref _track[slot];
            int def = u.Definition.Value;
            kinds[_group[def]]++;
            if (_unitIds[def] == "warrior") kinds[6]++; else if (_unitIds[def] == "firewarrior") kinds[7]++;
            if (first < 0) first = k.Cell;
            sx += Wrap((k.Cell & _mask) - (first & _mask));
            sz += Wrap(k.Cell / _cells - first / _cells);
            n++;
            if (k.RodeAt == _tick) r.Rode.Add(u.Id.Raw);
            else if (k.BridgedAt == _tick) r.Bridged.Add(u.Id.Raw);
            enemyLand |= Zone(t, k.Cell) == "enemy";
        }

        if (n == 0) return;
        r.Centre = (((first & _mask) + sx / n) & _mask) + ((first / _cells + sz / n) & _mask) * _cells;
        r.TargetCell = CellIndex(q.Target);
        if (enemyLand) r.InEnemyLand++;
        EntityId shaman = _view.ShamanLife.ShamanOf(t.Tribe);
        if (!shaman.IsNone && _view.Entities.Units.TryRead(shaman, out int her) && Dist2(_track[her].Cell, r.Centre) <= AttackCastCells * AttackCastCells) r.WithShaman++;
        if (r.LaunchTick < 0)
        {
            r.LaunchTick = _tick;
            r.Launch = kinds;
            r.Distance = Dist(r.Centre, r.TargetCell);
            r.Target = "point";
            if (q.TargetEntity.Kind == EntityKind.Building && _view.Entities.Buildings.TryRead(q.TargetEntity, out int b)) r.Target = _buildingIds[_view.Entities.Buildings.Read(b).Definition.Value];
            else if (q.TargetEntity.Kind == EntityKind.Unit && _view.Entities.Units.TryRead(q.TargetEntity, out int us)) r.Target = _unitIds[_view.Entities.Units.Read(us).Definition.Value];
        }

        if (r.EngageTick < 0 && q.State == SquadState.Engage)
        {
            r.EngageTick = _tick;
            r.Engage = kinds;
            T enemy = _byRaw[q.Enemy.Raw];
            if (enemy != null) Defenders(enemy, r.Centre, out _, out r.Defenders, out _, out r.Towers, null);
        }
    }

    void WriteRaid(Raid r)
    {
        if (r.LaunchTick < 0) return;
        var none = new[] { -1, -1, -1, -1, -1, -1, -1, -1 };
        _attacksOut.WriteLine(string.Join(",", r.By.Raw, r.Task, r.Role, r.Mode, r.Enemy, r.LaunchTick, r.EngageTick, string.Join(",", r.Launch), string.Join(",", r.Engage ?? none),
            r.Distance.ToString("0.0", Inv), r.Target, r.Rode.Count, r.Bridged.Count, r.InEnemyLand, r.WithShaman, r.Defenders, r.Towers, Join(r.Casts)));
    }

    // What the defender has: its soldiers, those within AnswerCells, the posts and the manned towers there.
    void Defenders(T d, int cell, out int soldiers, out int close, out int posts, out int towers, Dictionary<string, int> duties)
    {
        soldiers = close = posts = towers = 0;
        var units = d.Ai.Units;
        for (int i = 0; i < units.Count; i++)
        {
            ref readonly OwnUnit u = ref units.At(i);
            int g = _group[u.Definition.Value];
            if (g != Soldier && g != Preacher) continue;
            soldiers++;
            if (duties != null) Up(duties, _duties[DutyOf(u.Id, d)]);
            if (Dist2(CellIndex(u.Position), cell) <= AnswerCells * AnswerCells) close++;
        }

        var plan = d.Ai.Defence;
        for (int i = 0; i < plan.Count; i++)
        {
            ref DefencePost p = ref plan.At(i);
            if (p.Kind != DefencePostKind.Tower && p.Held > 0 && Dist2((p.Cell.X & _mask) + (p.Cell.Z & _mask) * _cells, cell) <= AnswerCells * AnswerCells) posts++;
        }

        var buildings = _view.Entities.Buildings;
        for (int s = 0; s < buildings.HighWater; s++)
        {
            if (!buildings.IsAliveSlot(s)) continue;
            ref readonly BuildingData b = ref buildings.Read(s);
            if (b.Owner != d.Tribe || b.Phase != BuildingPhase.Active || _buildingIds[b.Definition.Value] != "tower") continue;
            if (_view.Rosters.Count(s, RosterKind.Occupants) > 0 && Dist2(CellIndex(b.Transform.Position), cell) <= AnswerCells * AnswerCells) towers++;
        }
    }

    // ---------- visits to enemy land ----------
    void BeginPresence()
    {
        foreach (Incursion v in _in) { if (v == null) continue; v.Now = 0; Array.Clear(v.Kinds, 0, v.Kinds.Length); }
    }

    // A soldier, preacher or shaman of t stands on a cell: is it another tribe's land (and not its own too)?
    void Presence(T t, EntityId id, in Track k, in UnitData u, int group, int duty)
    {
        int land = _land[k.Cell] & ~_friends[t.Raw];
        if (land == 0 || (_land[k.Cell] & t.Bit) != 0 || u.InBuilding) return;
        foreach (T d in _tribes)
        {
            if ((land & d.Bit) == 0) continue;
            Incursion v = _in[t.Raw, d.Raw];
            if (v == null)
            {
                _in[t.Raw, d.Raw] = v = new Incursion { By = t, On = d, Start = _tick, Cell = k.Cell };
                Defenders(d, k.Cell, out v.Soldiers, out v.Close, out v.Posts, out v.Towers, v.Duties);
            }

            v.Last = _tick;
            v.Now++;
            v.Kinds[group]++;
            v.Rode |= k.RodeAt >= 0 && _tick - k.RodeAt <= 120 * Tps;
            v.Bridged |= k.BridgedAt >= 0 && _tick - k.BridgedAt <= 120 * Tps;
            if (d.Ai.Base.HasCentre) v.Nearest = Math.Min(v.Nearest, Dist(k.Cell, CellIndex(d.Ai.Base.Centre)));
            if (v.Now > v.Max) { v.Max = v.Now; Array.Copy(v.Kinds, v.MaxKinds, v.Kinds.Length); }
        }
    }

    void CloseIncursions(bool all)
    {
        foreach (T a in _tribes)
            foreach (T d in _tribes)
            {
                Incursion v = _in[a.Raw, d.Raw];
                if (v == null || !all && _tick - v.Last < IncursionQuiet) continue;
                _in[a.Raw, d.Raw] = null;
                _incursionsOut.WriteLine(string.Join(",", a.Raw, d.Raw, v.Start, (v.Last - v.Start) / Tps, v.Max, v.MaxKinds[Soldier], v.MaxKinds[Preacher], v.MaxKinds[Shaman], v.Rode ? 1 : 0, v.Bridged ? 1 : 0,
                    v.Nearest.ToString("0.0", Inv), v.ByDeaths, v.OnDeaths, v.ByLost, v.OnLost, v.Razed, Join(v.CastsBy), Join(v.CastsOn), v.Contact < 0 ? "" : ((v.Contact - v.Start) / Tps).ToString(Inv), v.ContactBy,
                    Join(v.Kills), v.Soldiers, v.Close, v.Posts, v.Towers, Join(v.Duties)));
            }
    }
}
