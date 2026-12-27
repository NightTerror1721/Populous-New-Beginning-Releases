#!/usr/bin/env python3
"""Self-play league driver (plan: liga de autojuego, L2). Standard library only; run with python3 -I.

Commands (OUT = a tanda folder; every step is resumable: finished games are never replayed):
  levels  OUT                     write the 1v1 trims of the 3-4 tribe multiplayer maps to OUT/levels/
  run     CONFIG OUT              play every job of the config (contestants x opponents x maps x sides x seeds)
  rate    OUT [--reference ID]    ratings.csv, pairs.csv and report.md from the finished games
  detect  OUT [CONFIG]            incidents.csv + incidents_summary.csv over every finished game
  check   OUT [N]                 replay N finished games without probes and compare hashes (determinism)
  evolve  CONFIG OUT              evolutionary search over the config's genes (state.json, resumable)
  view    GAME_DIR [WATER]        replay a finished game into GAME_DIR/view/ (replay.bjson + incidents.json) for the
                                  viewer's "Watch league game" (plan F19.7 P16); WATER = 1 for a water map's checks

Config (JSON): see configs/*.json and README.md.
"""
import argparse
import concurrent.futures as cf
import csv
import glob
import hashlib
import json
import os
import random
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import detect  # noqa: E402
import rating  # noqa: E402

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
RUNNER = os.path.join(HERE, "..", "Runner", "bin", "Release", "net8.0", "AiLeague.dll")
LEVELS = os.path.join(REPO, "Assets", "Populous", "Content", "Levels")


# ---------------------------------------------------------------- levels
def trim_levels(out_dir):
    """1v1 variants (tribes 1 and 2) of the multiplayer maps with 3-4 tribes, as the AI cycle used them."""
    os.makedirs(out_dir, exist_ok=True)
    keep = {1, 2}
    ok = lambda o: o == 0 or o in keep  # noqa: E731
    made = []
    for f in sorted(glob.glob(os.path.join(LEVELS, "multiplayer-*.json"))):
        d = json.load(open(f, encoding="utf-8"))
        if len(d["tribes"]) <= 2:
            continue
        d["tribes"] = [t for t in d["tribes"] if t["id"] in keep]
        for t in d["tribes"]:
            t["alliances"] = [a for a in t.get("alliances", []) if a in keep]
        pmap, placements = {}, []
        for i, p in enumerate(d["placements"]):
            if ok(p.get("owner", 0)):
                pmap[i] = len(placements)
                placements.append(p)
        d["placements"] = placements
        triggers = d.get("triggers", [])
        alive = [ok(t.get("owner", 0)) and (t.get("site", -1) < 0 or t["site"] in pmap) for t in triggers]
        tmap, kept = {}, []
        for i, t in enumerate(triggers):
            if alive[i]:
                tmap[i] = len(kept)
                kept.append(t)
        for t in kept:
            if t.get("site", -1) >= 0:
                t["site"] = pmap[t["site"]]
            links = []
            for link in t.get("links", []):
                if "placement" in link and link["placement"] in pmap:
                    links.append({"placement": pmap[link["placement"]]})
                elif "trigger" in link and link["trigger"] in tmap:
                    links.append({"trigger": tmap[link["trigger"]]})
            t["links"] = links
        d["triggers"] = kept
        d["id"] = d["id"] + "-1v1"
        path = os.path.join(out_dir, os.path.basename(f)[:-5] + "-1v1.json")
        json.dump(d, open(path, "w", encoding="utf-8"), indent=2)
        made.append(path)
    return made


def level_path(name, out):
    """A map name of the config: 'multiplayer-080' (repo level) or 'multiplayer-110-1v1' (trim in OUT/levels)."""
    if name.endswith("-1v1"):
        path = os.path.join(out, "levels", name + ".json")  # run_jobs makes the trims before its pool
        if not os.path.exists(path):
            trim_levels(os.path.join(out, "levels"))
        return path
    return os.path.join(LEVELS, name + ".json")


# ---------------------------------------------------------------- jobs
def seat_arg(entry):
    params = ",".join("%s=%d" % (k, v) for k, v in sorted(entry.get("params", {}).items()))
    return "%s/%s/%s" % (entry.get("character") or "-", entry.get("skill", "-"), params)


def entry_key(entry):
    """Stable id of a contestant's content (its id may be reused for another genome)."""
    return hashlib.sha1(seat_arg(entry).encode()).hexdigest()[:10]


def jobs_of(cfg, out, contestants=None, maps=None):
    contestants = contestants if contestants is not None else cfg["contestants"]
    opponents = cfg.get("anchors", [])
    schedule = cfg.get("schedule", "vs-anchors")
    maps = maps if maps is not None else cfg["maps"]["train"]
    pairs = []
    if schedule == "round-robin":
        pool = contestants + [a for a in opponents if a["id"] not in {c["id"] for c in contestants}]
        for i in range(len(pool)):
            for j in range(i + 1, len(pool)):
                pairs.append((pool[i], pool[j]))
    else:
        for c in contestants:
            for a in opponents:
                if a["id"] != c["id"]:
                    pairs.append((c, a))
    jobs = []
    for a, b in pairs:
        for m in maps:
            for seed in cfg.get("seeds", [909]):
                for side in (0, 1):
                    first, second = (a, b) if side == 0 else (b, a)
                    name = "%s_s%d_%s_%s" % (m, seed, first["id"], second["id"])
                    jobs.append({"name": name, "map": m, "seed": seed, "minutes": cfg.get("minutes", 60),
                                 "seats": [first, second], "dir": os.path.join(out, "games", name),
                                 "key": entry_key(first) + entry_key(second)})
    return jobs


def run_job(job, out):
    meta = os.path.join(job["dir"], "meta.json")
    job_file = os.path.join(job["dir"], "job.json")
    if os.path.exists(meta) and os.path.exists(job_file) and json.load(open(job_file)).get("key") == job["key"]:
        return job["name"], "cached"
    os.makedirs(job["dir"], exist_ok=True)
    cmd = ["dotnet", RUNNER, level_path(job["map"], out), str(job["seed"]), str(job["minutes"]), job["dir"], "--repo", REPO]
    for s in job["seats"]:
        cmd += ["--seat", seat_arg(s)]
    json.dump({k: job[k] for k in ("name", "map", "seed", "minutes", "seats", "key")} | {"cmd": cmd},
              open(os.path.join(job["dir"], "job.json"), "w"), indent=1)
    p = subprocess.run(cmd, capture_output=True, text=True)
    with open(os.path.join(out, "_log.txt"), "a") as log:
        log.write((p.stdout.strip() or ("FAIL " + job["name"] + " " + p.stderr[-400:])) + "\n")
    return job["name"], "ok" if p.returncode == 0 else "rc%d" % p.returncode


def run_jobs(jobs, out, procs):
    os.makedirs(out, exist_ok=True)
    for m in sorted({j["map"] for j in jobs}):
        level_path(m, out)  # make the 1v1 trims once, before parallel games read them
    done = 0
    with cf.ThreadPoolExecutor(max_workers=procs) as pool:
        for name, status in pool.map(lambda j: run_job(j, out), jobs):
            done += 1
            if status not in ("ok", "cached"):
                print("job", name, status, flush=True)
            if done % 20 == 0:
                print("%d/%d" % (done, len(jobs)), flush=True)


# ---------------------------------------------------------------- results
def results(out):
    """Every finished 2-seat game: dict with ids, scores and the raw tribes."""
    rows = []
    for jf in sorted(glob.glob(os.path.join(out, "games", "*", "job.json"))):
        d = os.path.dirname(jf)
        if not os.path.exists(os.path.join(d, "tribes.json")) or not os.path.exists(os.path.join(d, "meta.json")):
            continue
        job = json.load(open(jf))
        meta = json.load(open(os.path.join(d, "meta.json")))
        tribes = json.load(open(os.path.join(d, "tribes.json")))
        if len(tribes) != 2 or len(job["seats"]) != 2:
            continue
        a, b = job["seats"][0]["id"], job["seats"][1]["id"]
        t1, t2 = tribes[0], tribes[1]
        if meta.get("end") == "crash":
            continue
        if t1.get("winner"):
            s = 1.0
        elif t2.get("winner"):
            s = 0.0
        else:
            p1, p2 = t1.get("people_end", 0), t2.get("people_end", 0)
            s = 0.5 if p1 + p2 == 0 else p1 / (p1 + p2)
        rows.append({"dir": d, "map": job["map"], "seed": job["seed"], "a": a, "b": b, "score": s,
                     "decided": meta.get("end") == "decided", "ticks": meta.get("end_tick", 0), "wall": meta.get("wall_s", 0)})
    return rows


def rate(out, reference=None):
    rows = results(out)
    games = [(r["a"], r["b"], r["score"]) for r in rows]
    if not games:
        print("no finished games")
        return {}
    r = rating.fit(games, reference)
    ci = rating.bootstrap(games, reference)
    pairs = rating.pair_table(games)
    with open(os.path.join(out, "ratings.csv"), "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["id", "elo", "low90", "high90", "games", "mean_score"])
        for i in sorted(r, key=lambda k: -r[k]):
            mine = [g[2] if g[0] == i else 1 - g[2] for g in games if i in (g[0], g[1])]
            w.writerow([i, round(r[i]), round(ci[i][0]), round(ci[i][1]), len(mine), round(sum(mine) / len(mine), 3)])
    with open(os.path.join(out, "pairs.csv"), "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["a", "b", "score_a", "games"])
        for (a, b), (s, n) in sorted(pairs.items()):
            w.writerow([a, b, round(s / n, 3), n])
    decided = sum(1 for x in rows if x["decided"])
    wall = sum(x["wall"] for x in rows)
    lines = ["# League report: %s" % os.path.basename(os.path.abspath(out)), "",
             "games %d, decided %d (%.0f %%), sim wall %.0f s (%.1f s/game)" % (len(rows), decided, 100.0 * decided / len(rows), wall, wall / len(rows)),
             "", "| id | elo | 90 % CI | games | mean score |", "|---|---|---|---|---|"]
    for i in sorted(r, key=lambda k: -r[k]):
        mine = [g[2] if g[0] == i else 1 - g[2] for g in games if i in (g[0], g[1])]
        lines.append("| %s | %+d | %+d..%+d | %d | %.3f |" % (i, r[i], ci[i][0], ci[i][1], len(mine), sum(mine) / len(mine)))
    lines += ["", "| a | b | score a | games |", "|---|---|---|---|"]
    for (a, b), (s, n) in sorted(pairs.items()):
        lines.append("| %s | %s | %.3f | %d |" % (a, b, s / n, n))
    open(os.path.join(out, "report.md"), "w").write("\n".join(lines) + "\n")
    print("\n".join(lines[:8 + len(r)]))
    return r


def detect_all(out, water_maps=()):
    rows, counts = [], {}
    for jf in sorted(glob.glob(os.path.join(out, "games", "*", "job.json"))):
        d = os.path.dirname(jf)
        if not os.path.exists(os.path.join(d, "meta.json")):
            continue
        job = json.load(open(jf))
        seats = {i + 1: s["id"] for i, s in enumerate(job["seats"])}
        for inc in detect.game(d, water=job["map"] in water_maps):
            inc["game"] = job["name"]
            inc["seat"] = seats.get(inc["tribe"], "")
            inc["repro"] = " ".join(job["cmd"][:5] + ["<out>"] + job["cmd"][6:] + ["--ticks", str(max(1, inc["tick"]))])
            rows.append(inc)
            key = (inc["group"], inc["kind"])
            c = counts.setdefault(key, [0, 0, set()])
            c[0] += 1
            c[1] = max(c[1], inc["severity"])
            c[2].add(job["name"])
    cols = ["game", "seat", "tribe", "group", "kind", "severity", "tick", "x", "z", "value", "detail", "repro"]
    with open(os.path.join(out, "incidents.csv"), "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in sorted(rows, key=lambda r: (-r["severity"], r["kind"], r["game"])):
            w.writerow(r)
    with open(os.path.join(out, "incidents_summary.csv"), "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["group", "kind", "count", "games", "max_severity"])
        for (g, k), (n, sev, games) in sorted(counts.items(), key=lambda kv: -kv[1][0]):
            w.writerow([g, k, n, len(games), sev])
    print("%d incidents in %d kinds" % (len(rows), len(counts)))
    return counts


def check(out, n=8, seed=1):
    rows = results(out)
    rng = random.Random(seed)
    bad = 0
    for r in rng.sample(rows, min(n, len(rows))):
        job = json.load(open(os.path.join(r["dir"], "job.json")))
        meta = json.load(open(os.path.join(r["dir"], "meta.json")))
        tmp = os.path.join(out, "_check", job["name"])
        os.makedirs(tmp, exist_ok=True)
        hash_file = os.path.join(tmp, "hash.txt")
        if os.path.exists(hash_file):
            os.remove(hash_file)
        p = subprocess.run(job["cmd"][:5] + [tmp] + job["cmd"][6:] + ["--norec", "--ticks", str(meta["end_tick"])], capture_output=True)
        if p.returncode != 0 or not os.path.exists(hash_file):
            bad += 1
            print("REPLAY FAILED " + job["name"])
            continue
        tick, world, ai = open(hash_file).read().split()
        same = world == meta["world_hash"] and ai == meta["ai_hash"]
        bad += 0 if same else 1
        print(("same " if same else "DIFFERENT ") + job["name"])
        if not same:
            with open(os.path.join(r["dir"], "incidents.csv"), "a") as f:
                f.write("%s,nondeterministic,0,,-1,-1,0,replay %s %s vs %s %s\n" % (meta["end_tick"], world, ai, meta["world_hash"], meta["ai_hash"]))
    return bad


def view(game_dir, water=False):
    """GAME_DIR/view/{replay.bjson, incidents.json}: the game played again with a replay recorded, and its incidents."""
    with open(os.path.join(game_dir, "job.json")) as f:
        job = json.load(f)
    with open(os.path.join(game_dir, "meta.json")) as f:
        meta = json.load(f)
    out = os.path.join(game_dir, "view")
    os.makedirs(out, exist_ok=True)
    for stale in ("replay.bjson", "hash.txt", "incidents.json"):
        if os.path.exists(os.path.join(out, stale)):
            os.remove(os.path.join(out, stale))  # a failed run must not read the last good one
    p = subprocess.run(job["cmd"][:5] + [out] + job["cmd"][6:] + ["--norec", "--replay", "--ticks", str(meta["end_tick"])],
                       capture_output=True, text=True)
    if p.returncode != 0 or not os.path.exists(os.path.join(out, "replay.bjson")):
        print(p.stderr)
        return 1
    with open(os.path.join(out, "hash.txt")) as f:
        tick, world, ai = f.read().split()
    if world != meta["world_hash"]:
        print("WARNING: the replayed game is not the recorded one (%s vs %s)" % (world, meta["world_hash"]))
    keys = ("tick", "kind", "group", "severity", "tribe", "x", "z", "value", "detail")
    incidents = [{k: inc[k] for k in keys} for inc in detect.game(game_dir, water=water)]
    doc = {"format": "populous-league-incidents", "version": 1, "game": job["name"], "incidents": incidents}
    with open(os.path.join(out, "incidents.json"), "w") as f:
        json.dump(doc, f, indent=2)
    print("%s: %d incidents -> %s" % (job["name"], len(incidents), out))
    return 0


# ---------------------------------------------------------------- evolution
def effective(entry, out, level="multiplayer-080"):
    """The effective parameter values of a contestant (character, skill, genome) as the runner resolves them."""
    path = os.path.join(out, "_effective.json")
    subprocess.run(["dotnet", RUNNER, level_path(level, out), "1", "0", out, "--repo", REPO, "--seat", seat_arg(entry),
                    "--params-out", path], check=True, capture_output=True)
    return json.load(open(path))[0]


def evolve(cfg, out):
    """(mu + lambda) search over cfg['evolve']['genes'] for contestants based on cfg['base'], scored against the anchors.

    Each generation: the elites plus mutated / crossed children play every anchor on the train maps; the best of the
    generation (challenger) plays the champion and the anchors on the validate maps and replaces the champion when its
    head-to-head mean is >= promote_score with the lower 90 % bound above 0.5 (vs_anchors is logged, not used).
    Contestant ids come from their genome and every generation shares OUT/train, so an elite's games are never replayed,
    and the RNG is seeded per generation, so a resumed search makes the same children.
    """
    ev = cfg["evolve"]
    genes = ev["genes"]  # [{id, min, max, start?}]
    rng = random.Random(0)
    state_path = os.path.join(out, "state.json")
    os.makedirs(out, exist_ok=True)
    base = dict(cfg["base"])
    if os.path.exists(state_path):
        state = json.load(open(state_path))
    else:
        start = dict(base.get("params", {}))
        resolved = effective(base, out)
        for g in genes:
            if g["id"] not in resolved:
                raise KeyError("gene %s is not an AI parameter" % g["id"])
            start.setdefault(g["id"], g["start"] if "start" in g else resolved[g["id"]])
        state = {"generation": 0, "champion": start, "elites": [start], "history": []}

    def clamp(g, v):
        return int(max(g["min"], min(g["max"], round(v))))

    def child():
        p = dict(rng.choice(state["elites"]))
        if len(state["elites"]) > 1 and rng.random() < ev.get("crossover", 0.3):
            q = rng.choice(state["elites"])
            p = {k: (p[k] if rng.random() < 0.5 else q.get(k, p[k])) for k in p}
        before = dict(p)
        for _ in range(8):  # a child equal to an elite would only replay its games
            for g in genes:
                if rng.random() < ev.get("mutate_rate", 0.3):
                    span = g["max"] - g["min"]
                    p[g["id"]] = clamp(g, p[g["id"]] + rng.gauss(0, ev.get("sigma", 0.15) * span))
            if p != before and p not in state["elites"]:
                break
        return p

    def entry(params):
        key = hashlib.sha1(json.dumps(params, sort_keys=True).encode()).hexdigest()[:8]
        return dict(base, id="c" + key, params=params)

    while state["generation"] < ev.get("generations", 10):
        gen = state["generation"] + 1
        rng.seed(ev.get("seed", 1) * 100003 + gen)
        pop = [dict(e) for e in state["elites"]]
        while len(pop) < ev.get("population", 16):
            pop.append(child())
        contestants = []
        for p in pop:
            c = entry(p)
            if c["id"] not in {x["id"] for x in contestants}:
                contestants.append(c)
        tdir = os.path.join(out, "train")
        run_jobs(jobs_of(cfg, tdir, contestants), tdir, cfg.get("procs", 4))
        rows = results(tdir)
        score = {c["id"]: [] for c in contestants}
        for r in rows:
            if r["a"] in score:
                score[r["a"]].append(r["score"])
            if r["b"] in score:
                score[r["b"]].append(1 - r["score"])
        ranked = sorted(contestants, key=lambda c: -(sum(score[c["id"]]) / max(1, len(score[c["id"]]))))
        elites = [c["params"] for c in ranked[:ev.get("elites", 4)]]
        json.dump([{"id": c["id"], "score": round(sum(score[c["id"]]) / max(1, len(score[c["id"]])), 4), "params": c["params"]}
                   for c in ranked], open(os.path.join(out, "gen%03d.json" % gen), "w"), indent=1)
        best = ranked[0]
        champ = entry(state["champion"])
        champ["id"] = "k" + champ["id"][1:]  # the champion as an opponent: its own id, apart from the train contestants
        vdir = os.path.join(out, "validate")
        vcfg = dict(cfg, schedule="vs-anchors", anchors=cfg["anchors"] + [champ])
        if best["params"] != state["champion"]:
            run_jobs(jobs_of(vcfg, vdir, [best], cfg["maps"]["validate"]), vdir, cfg.get("procs", 4))
        vr = [r for r in results(vdir) if best["id"] in (r["a"], r["b"])]
        mine = lambda r: r["score"] if r["a"] == best["id"] else 1 - r["score"]  # noqa: E731
        head = [mine(r) for r in vr if champ["id"] in (r["a"], r["b"])]
        vs_anchors = [mine(r) for r in vr if champ["id"] not in (r["a"], r["b"])]
        m, lo, hi = rating.win_ci(head) if head else (0.5, 0.5, 0.5)  # the champion itself is best: nothing to play
        promoted = bool(head) and m >= ev.get("promote_score", 0.55) and lo > 0.5
        if promoted:
            state["champion"] = best["params"]
        state["elites"] = elites
        state["generation"] = gen
        state["history"].append({"generation": gen, "best": best["id"], "train": round(sum(score[best["id"]]) / max(1, len(score[best["id"]])), 3),
                                 "vs_champion": round(m, 3), "low90": round(lo, 3), "vs_anchors": round(sum(vs_anchors) / max(1, len(vs_anchors)), 3),
                                 "promoted": promoted})
        json.dump(state, open(state_path, "w"), indent=1)
        print(json.dumps(state["history"][-1]), flush=True)
    return state


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("command", choices=["levels", "run", "rate", "detect", "check", "evolve", "view"])
    ap.add_argument("args", nargs="*")
    ap.add_argument("--reference", default=None)
    ap.add_argument("--procs", type=int, default=None)
    a = ap.parse_args()
    if a.command == "levels":
        print("\n".join(trim_levels(os.path.join(a.args[0], "levels"))))
    elif a.command in ("run", "evolve"):
        cfg = json.load(open(a.args[0]))
        out = a.args[1]
        if a.procs:
            cfg["procs"] = a.procs
        if a.command == "run":
            run_jobs(jobs_of(cfg, out), out, cfg.get("procs", 4))
            rate(out, a.reference or cfg.get("reference"))
            detect_all(out, set(cfg.get("water_maps", [])))
        else:
            evolve(cfg, out)
    elif a.command == "rate":
        rate(a.args[0], a.reference)
    elif a.command == "detect":
        cfg = json.load(open(a.args[1])) if len(a.args) > 1 else {}
        detect_all(a.args[0], set(cfg.get("water_maps", [])))
    elif a.command == "check":
        sys.exit(1 if check(a.args[0], int(a.args[1]) if len(a.args) > 1 else 8) else 0)
    elif a.command == "view":
        sys.exit(view(a.args[0], len(a.args) > 1 and a.args[1] == "1"))


if __name__ == "__main__":
    main()
