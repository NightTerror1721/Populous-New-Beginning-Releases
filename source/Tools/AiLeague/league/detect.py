"""Incident detectors over one game's runner output (Runner/*Probe + Recorder tables).

Each detector yields dicts: kind, group, severity (1 low, 2 medium, 3 severe), tick, tribe, x, z, value, detail.
Thresholds live in THRESHOLDS so a tanda can tune them; the live ones (mana_wasted, charge_unused, vehicle_*,
surrendered, exception) come from incidents.csv written by IncidentProbe.
"""
import csv
import json
import math
import os

TPS = 48
THRESHOLDS = {
    "stuck_s": 40,            # nav episode at least this long
    "stuck_severe_s": 120,
    "retreat_win_ratio": 1.5,  # retreated although enemy_deaths >= ratio * own_deaths
    "defence_slow_s": 20,
    "defence_min_hits": 5,
    "unclosed_min": 10,        # finishable minutes with the game ending on time
    "hopeless_pct": 25,        # own people below this % of the strongest enemy...
    "hopeless_min": 5,         # ...for this many minutes without surrendering
    "early_surrender_pct": 60,
    "idle_brave_pct": 30,
    "stalled_s": 120,
    "goal_changes_per_10min": 12,
    "fail_loop": 10,           # same task kind + fail reason this many times
    "space_nn_cells": 6.0,     # mean nearest-neighbour distance between own buildings
    "far_factor": 3.0,         # building farther than this x the median distance to the tribe's centroid
    "contested_cells": 6,      # new own building this close to an enemy building
    "wasted_mana_min": 3,      # minutes with mana wasted
}

GROUPS = {
    "stuck_unit": "movement", "failloop_unit": "movement", "vehicle_stuck": "movement", "vehicle_waiting": "movement",
    "wasted_space": "building", "far_building": "building", "contested_building": "building",
    "mana_wasted": "spells", "charge_unused": "spells", "spell_overuse": "spells", "no_spells": "spells",
    "retreat_without_fight": "attack", "retreat_while_winning": "attack", "engaged_no_raze": "attack",
    "slow_defence": "attack", "unclosed_win": "attack",
    "late_surrender": "strategy", "no_surrender": "strategy", "early_surrender": "strategy", "indecision": "strategy",
    "task_fail_loop": "strategy", "idle_economy": "strategy", "ai_stalled": "strategy", "water_passive": "strategy",
    "exception": "technical", "crash": "technical", "nondeterministic": "technical",
}


def _rows(path):
    if not os.path.exists(path):
        return []
    with open(path, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def _i(v, default=-1):
    try:
        return int(float(v))
    except (TypeError, ValueError):
        return default


def _inc(kind, severity, tick, tribe, value=0, detail="", x=-1, z=-1):
    return {"kind": kind, "group": GROUPS.get(kind, "other"), "severity": severity, "tick": _i(tick, 0), "tribe": _i(tribe, 0),
            "x": _i(x), "z": _i(z), "value": value, "detail": detail}


def _wrap(d, cells):
    d = abs(d) % cells
    return min(d, cells - d)


def game(path, water=False):
    """All incidents of the game in folder `path`."""
    meta = json.load(open(os.path.join(path, "meta.json")))
    tribes = json.load(open(os.path.join(path, "tribes.json")))
    cells = meta.get("cells", 128)
    T = THRESHOLDS
    out = []
    if meta.get("end") == "crash":
        out.append(_inc("crash", 3, meta.get("end_tick", 0), 0, 0, "match threw"))

    # live probe rows
    wasted = {}
    for r in _rows(os.path.join(path, "incidents.csv")):
        k = r["kind"]
        if k == "mana_wasted":
            wasted.setdefault(_i(r["tribe"]), []).append(r)
            continue
        sev = {"exception": 3, "vehicle_stuck": 2, "vehicle_waiting": 1, "charge_unused": 1, "surrendered": 0}.get(k, 1)
        if k == "surrendered":
            if _i(r["value"]) >= T["early_surrender_pct"]:
                out.append(_inc("early_surrender", 2, r["tick"], r["tribe"], _i(r["value"]), "own people % of the strongest enemy"))
            continue
        out.append(_inc(k, sev, r["tick"], r["tribe"], _i(r["value"]), (r.get("subject", "") + " " + r.get("detail", "")).strip(),
                        _i(r["x"]), _i(r["z"])))
    for tribe, rows in wasted.items():
        if len(rows) >= T["wasted_mana_min"]:
            out.append(_inc("mana_wasted", 1, rows[0]["tick"], tribe, sum(_i(r["value"], 0) for r in rows),
                            "%d minutes with every charge full" % len(rows)))

    # movement
    for r in _rows(os.path.join(path, "nav_episodes.csv")):
        dur = float(r.get("dur_s") or 0)
        if r.get("owner") in ("0", "", None):
            continue  # wild people
        if r["kind"] == "failloop":
            out.append(_inc("failloop_unit", 2, r["start"], r["owner"], dur, r.get("unit", "") + " " + r.get("act", ""), _i(r["x"]), _i(r["z"])))
        elif dur >= T["stuck_s"]:
            sev = 3 if dur >= T["stuck_severe_s"] else 2
            out.append(_inc("stuck_unit", sev, r["start"], r["owner"], round(dur), r["kind"] + " " + r.get("unit", "") + " " + r.get("act", ""),
                            _i(r["x"]), _i(r["z"])))

    # attack and defence
    for r in _rows(os.path.join(path, "squads.csv")):
        if r["role"] in ("Defence", "Guard", "Escort"):
            continue
        retreat, engage = _i(r["t_retreat"]), _i(r["t_engage"])
        own, enemy, razed = _i(r["own_deaths"], 0), _i(r["enemy_deaths"], 0), _i(r["razed"], 0)
        if retreat >= 0 and engage < 0:
            out.append(_inc("retreat_without_fight", 2, retreat, r["tribe"], _i(r["members_last"], 0), r["role"] + " vs " + r["enemy"]))
        elif retreat >= 0 and enemy >= max(1, own) * T["retreat_win_ratio"]:
            out.append(_inc("retreat_while_winning", 2, retreat, r["tribe"], enemy - own, "%s killed %d lost %d" % (r["role"], enemy, own)))
        if engage >= 0 and razed == 0 and enemy > own and r["role"] in ("Finish", "Assault"):
            out.append(_inc("engaged_no_raze", 1, engage, r["tribe"], enemy, r["role"] + " won the fight but razed nothing"))
    for r in _rows(os.path.join(path, "defence.csv")):
        if _i(r["hits"], 0) < T["defence_min_hits"]:
            continue
        resp = r.get("response_s", "")
        if resp == "" or float(resp) > T["defence_slow_s"]:
            out.append(_inc("slow_defence", 2, r["start"], r["tribe"], resp or "none", "attacked by %s, %s hits" % (r["attacker"], r["hits"])))

    # strategy and economy
    for t in tribes:
        tr = t["tribe"]
        if t.get("finishable_min", 0) >= T["unclosed_min"] and meta.get("end") == "time":
            out.append(_inc("unclosed_win", 2, meta.get("end_tick", 0), tr, t["finishable_min"], "enemy beatable for this many minutes"))
        if t.get("idle_brave_pct", 0) >= T["idle_brave_pct"]:
            out.append(_inc("idle_economy", 1, 0, tr, t["idle_brave_pct"], "% of braves idle outside"))
        if t.get("longest_no_new_task_s", 0) >= T["stalled_s"] and t.get("people_end", 0) > 0:
            out.append(_inc("ai_stalled", 2, 0, tr, t["longest_no_new_task_s"], "seconds without a new task"))
        if sum((t.get("casts") or {}).values()) == 0 and t.get("people_end", 0) > 0:
            out.append(_inc("no_spells", 1, 0, tr, 0, "never cast"))
        if water and meta.get("end") == "time" and t.get("boarded", 0) == 0 and t.get("waves", 0) == 0:
            out.append(_inc("water_passive", 2, 0, tr, 0, "water map: no boarding and no waves"))
    out += _hopeless(path, tribes, meta)
    out += _indecision(path)
    out += _fail_loops(path)
    out += _layout(path, cells)
    return out


def _hopeless(path, tribes, meta):
    """late_surrender / no_surrender from the timeline: hopeless for hopeless_min minutes before giving up (or never)."""
    T = THRESHOLDS
    rows = _rows(os.path.join(path, "timeline.csv"))
    surrender = {}
    for r in _rows(os.path.join(path, "incidents.csv")):
        if r["kind"] == "surrendered":
            surrender[_i(r["tribe"])] = _i(r["tick"])
    by_tick = {}
    for r in rows:
        by_tick.setdefault(_i(r["tick"]), {})[_i(r["tribe"])] = _i(r["people"], 0)
    since, out, done = {}, [], set()
    for tick in sorted(by_tick):
        pop = by_tick[tick]
        for tr, p in pop.items():
            if tr in done or p <= 0:
                continue
            strongest = max([q for o, q in pop.items() if o != tr] or [0])  # any other tribe: allies count too (1v1 league)
            hopeless = strongest > 0 and p * 100 < T["hopeless_pct"] * strongest
            if not hopeless:
                since.pop(tr, None)
                continue
            since.setdefault(tr, tick)
            s_at = surrender.get(tr)
            if s_at is not None and s_at <= tick:
                late = (s_at - since[tr]) / (60.0 * TPS)
                if late >= T["hopeless_min"]:
                    out.append(_inc("late_surrender", 1, s_at, tr, round(late, 1), "minutes hopeless before surrendering"))
                done.add(tr)
            elif (tick - since[tr]) / (60.0 * TPS) >= 2 * T["hopeless_min"] and s_at is None:
                out.append(_inc("no_surrender", 1, tick, tr, round((tick - since[tr]) / (60.0 * TPS), 1), "minutes hopeless, never surrendered"))
                done.add(tr)
    return out


def _indecision(path):
    T = THRESHOLDS
    changes = {}
    last = {}
    for r in _rows(os.path.join(path, "ai.csv")):
        if r["module"] != "10" or r["reason"] != "10":   # Strategist goal decision
            continue
        tr, goal = _i(r["tribe"]), r["a"]
        if last.get(tr) not in (None, goal):
            changes.setdefault(tr, []).append(_i(r["tick"]))
        last[tr] = goal
    out = []
    window = 10 * 60 * TPS
    for tr, ticks in changes.items():
        j = 0
        for i, t in enumerate(ticks):
            while ticks[j] < t - window:
                j += 1
            if i - j + 1 >= T["goal_changes_per_10min"]:
                out.append(_inc("indecision", 1, t, tr, i - j + 1, "goal changes in 10 min"))
                break
    return out


def _fail_loops(path):
    T = THRESHOLDS
    counts = {}
    for r in _rows(os.path.join(path, "tasks.csv")):
        if r["status"] != "Failed":
            continue
        key = (_i(r["tribe"]), r["kind"], r["fail"])
        counts.setdefault(key, []).append(_i(r["ended"]))
    return [_inc("task_fail_loop", 1, ticks[0], k[0], len(ticks), "%s failed %s" % (k[1], k[2]))
            for k, ticks in counts.items() if len(ticks) >= T["fail_loop"]]


def _layout(path, cells):
    """wasted_space / far_building from the last building dump; contested_building from first sightings."""
    T = THRESHOLDS
    rows = _rows(os.path.join(path, "buildings.csv"))
    if not rows:
        return []
    out = []
    last_tick = max(_i(r["tick"]) for r in rows)
    first_seen = {}
    for r in rows:
        key = (r["owner"], r["type"], r["x"], r["z"])
        first_seen.setdefault(key, _i(r["tick"]))
    final = [r for r in rows if _i(r["tick"]) == last_tick and r["phase"] == "Active"]
    by_owner = {}
    for r in final:
        by_owner.setdefault(_i(r["owner"]), []).append((_i(r["x"]), _i(r["z"])))
    for owner, pts in by_owner.items():
        if len(pts) < 4:
            continue
        nn = []
        for i, (x, z) in enumerate(pts):
            nn.append(min(math.hypot(_wrap(x - a, cells), _wrap(z - b, cells)) for j, (a, b) in enumerate(pts) if j != i))
        mean_nn = sum(nn) / len(nn)
        if mean_nn >= T["space_nn_cells"]:
            out.append(_inc("wasted_space", 1, last_tick, owner, round(mean_nn, 1), "mean cells to the nearest own building"))
        cx = sum(p[0] for p in pts) / len(pts)
        cz = sum(p[1] for p in pts) / len(pts)
        dist = sorted(math.hypot(_wrap(x - cx, cells), _wrap(z - cz, cells)) for x, z in pts)
        median = dist[len(dist) // 2] or 1
        for x, z in pts:
            d = math.hypot(_wrap(x - cx, cells), _wrap(z - cz, cells))
            if d > T["far_factor"] * median and d > 10:
                out.append(_inc("far_building", 1, last_tick, owner, round(d), "cells from the base centroid", x, z))
    # contested: a building first seen next to an enemy building standing in that same dump
    standing = {}
    for r in rows:
        standing.setdefault(_i(r["tick"]), []).append((r["owner"], _i(r["x"]), _i(r["z"])))
    for (owner, typ, x, z), t in first_seen.items():
        x, z = _i(x), _i(z)
        if any(o != owner and max(_wrap(x - a, cells), _wrap(z - b, cells)) <= T["contested_cells"] for o, a, b in standing.get(t, [])):
            out.append(_inc("contested_building", 1, t, owner, 0, typ + " next to an enemy building", x, z))
    return out
