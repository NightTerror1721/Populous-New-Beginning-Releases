#!/usr/bin/env python3
"""Regression guard and nightly league (plan: liga de autojuego, L6). Standard library only; run with python3 -I.

  guard.py BASE HEAD OUT [--config configs/guard.json] [--procs N] [--cache DIR]

Plays the same fixed tanda on two versions of the repo (any git refs) and compares them. Each version is checked out
as a detached worktree (CACHE/src/<sha>), its runner built there, and its games kept in CACHE/runs/<sha>-<tanda>/ so a version
is only ever played once (the nightly run reuses the night before); worktrees are removed at the end. Exit 2 = the
guard itself failed (fetch, build). Writes OUT/guard.md + OUT/guard.json and exits 1
when a red flag is raised:
  crash      a game crashed (runner exit != 0 or end crash)          any
  determinism a replay without probes ended with another hash          any
  speed      sim wall per game                                        > +25 %
  decided    decided games                                            > 15 points and 2 standard errors apart
  incident   an incident kind per game                                x1.5 and +0.5 a game (amber if only one holds)
  balance    a character's mean score vs the reference                > 0.12 and 2 standard errors apart
(a shift past the margin but within 2 standard errors is amber)
Both sides of a game run the same code, so a change shows as these shifts, not as one version beating the other.
Nightly: guard.py <last night's sha> origin/develop OUT/nightly/<date> (scheduled in the cloud).
"""
import argparse
import collections
import glob
import hashlib
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import league  # noqa: E402

TOOL = os.path.abspath(os.path.join(HERE, ".."))
GIT_ROOT = os.path.abspath(os.path.join(TOOL, "..", ".."))

LIMITS = {"speed": 0.25, "decided": 0.15, "incident_ratio": 1.5, "incident_add": 0.5, "balance": 0.12}


def sha_of(ref):
    return subprocess.run(["git", "-C", GIT_ROOT, "rev-parse", ref], check=True, capture_output=True, text=True).stdout.strip()


def checkout(sha, cache):
    """A built worktree of sha: (repo dir, runner dll)."""
    src = os.path.join(cache, "src", sha[:12])
    if not os.path.exists(os.path.join(src, ".git")):
        os.makedirs(os.path.dirname(src), exist_ok=True)
        subprocess.run(["git", "-C", GIT_ROOT, "worktree", "add", "--detach", "-f", src, sha], check=True, capture_output=True)
    runner = os.path.join(src, "Tools", "AiLeague", "Runner", "bin", "Release", "net8.0", "AiLeague.dll")
    if not os.path.exists(runner):
        p = subprocess.run(["dotnet", "build", "-c", "Release", os.path.join(src, "Tools", "AiLeague", "Runner")], capture_output=True, text=True)
        if p.returncode != 0:
            raise RuntimeError("build of %s failed:\n%s" % (sha[:12], p.stdout[-2000:]))
    return src, runner


def prune(cache):
    """Removes the worktrees (the games stay cached; a later run checks a ref out and builds it again in ~1 min)."""
    for src in glob.glob(os.path.join(cache, "src", "*")):
        subprocess.run(["git", "-C", GIT_ROOT, "worktree", "remove", "--force", src], capture_output=True)
    subprocess.run(["git", "-C", GIT_ROOT, "worktree", "prune"], capture_output=True)


def play(sha, cfg, cache, procs):
    """Plays the tanda on sha (cached) and returns its summary."""
    src, runner = checkout(sha, cache)
    league.REPO, league.RUNNER = src, runner
    league.LEVELS = os.path.join(src, "Assets", "Populous", "Content", "Levels")
    # Per sha and tanda: a changed config (minutes, maps, seeds...) must not reuse or mix in another tanda's games.
    tanda = hashlib.sha1(json.dumps({k: v for k, v in cfg.items() if k not in ("doc", "procs")}, sort_keys=True).encode()).hexdigest()[:8]
    out = os.path.join(cache, "runs", sha[:12] + "-" + tanda)
    jobs = league.jobs_of(cfg, out)
    league.run_jobs(jobs, out, procs)
    counts = league.detect_all(out, set(cfg.get("water_maps", [])))
    bad = league.check(out, cfg.get("check_games", 4))
    return summary(out, jobs, counts, bad, cfg.get("reference"))


def summary(out, jobs, counts, nondeterministic, reference):
    rows = league.results(out)
    crashes = 0
    for job in jobs:
        meta = os.path.join(job["dir"], "meta.json")
        if not os.path.exists(meta) or json.load(open(meta)).get("end") == "crash":
            crashes += 1
    n = max(1, len(rows))
    vs = collections.defaultdict(list)
    for r in rows:
        if reference in (r["a"], r["b"]):
            other = r["b"] if r["a"] == reference else r["a"]
            vs[other].append(r["score"] if r["b"] == reference else 1 - r["score"])  # the character's score
    return {"games": len(rows), "jobs": len(jobs), "crashes": crashes, "nondeterministic": nondeterministic,
            "wall": sum(r["wall"] for r in rows) / n, "decided": sum(1 for r in rows if r["decided"]) / n,
            "incidents": {"%s/%s" % k: v[0] / n for k, v in counts.items()},
            "balance": {k: sum(v) / len(v) for k, v in vs.items()},
            "balance_sd": {k: _sd(v) for k, v in vs.items()}, "balance_n": {k: len(v) for k, v in vs.items()}}


def _sd(values):
    if len(values) < 2:
        return 0.5
    m = sum(values) / len(values)
    return (sum((x - m) ** 2 for x in values) / (len(values) - 1)) ** 0.5


def compare(base, head):
    """[(level 'red'|'amber', check, text)] of head against base."""
    flags = []
    if head["crashes"]:
        flags.append(("red", "crash", "%d of %d games crashed or never ended" % (head["crashes"], head["jobs"])))
    if head["nondeterministic"]:
        flags.append(("red", "determinism", "%d replays ended with another hash" % head["nondeterministic"]))
    if base["wall"] > 0 and head["wall"] > base["wall"] * (1 + LIMITS["speed"]):
        flags.append(("red", "speed", "sim wall %.1f -> %.1f s a game" % (base["wall"], head["wall"])))
    if abs(head["decided"] - base["decided"]) > LIMITS["decided"]:
        p = (head["decided"] + base["decided"]) / 2
        se = (p * (1 - p) * (1.0 / max(1, base["games"]) + 1.0 / max(1, head["games"]))) ** 0.5
        level = "red" if abs(head["decided"] - base["decided"]) > 2 * se else "amber"
        flags.append((level, "decided", "decided %.0f %% -> %.0f %%" % (100 * base["decided"], 100 * head["decided"])))
    for kind in sorted(set(base["incidents"]) | set(head["incidents"])):
        b, h = base["incidents"].get(kind, 0.0), head["incidents"].get(kind, 0.0)
        ratio = h > b * LIMITS["incident_ratio"] if b > 0 else h > 0
        add = h - b > LIMITS["incident_add"]
        if ratio and add:
            flags.append(("red", "incident", "%s %.2f -> %.2f a game" % (kind, b, h)))
        elif (ratio and h >= 0.25) or add:
            flags.append(("amber", "incident", "%s %.2f -> %.2f a game" % (kind, b, h)))
    for who in sorted(set(base["balance"]) | set(head["balance"])):
        b, h = base["balance"].get(who), head["balance"].get(who)
        if b is not None and h is not None and abs(h - b) > LIMITS["balance"]:
            # A code change reshuffles every game after its first effect, so 2 standard errors tell a shift from noise.
            se = (base["balance_sd"][who] ** 2 / base["balance_n"][who] + head["balance_sd"][who] ** 2 / head["balance_n"][who]) ** 0.5
            level = "red" if abs(h - b) > 2 * se else "amber"
            flags.append((level, "balance", "%s vs reference %.2f -> %.2f (2 SE %.2f)" % (who, b, h, 2 * se)))
    return flags


def report(base_sha, head_sha, base, head, flags):
    lines = ["# League guard %s -> %s" % (base_sha[:8], head_sha[:8]), "",
             "Verdict: **%s**" % ("RED" if any(f[0] == "red" for f in flags) else ("AMBER" if flags else "GREEN")), "",
             "| | base | head |", "|---|---|---|",
             "| games | %d | %d |" % (base["games"], head["games"]),
             "| crashes | %d | %d |" % (base["crashes"], head["crashes"]),
             "| nondeterministic | %d | %d |" % (base["nondeterministic"], head["nondeterministic"]),
             "| wall s/game | %.1f | %.1f |" % (base["wall"], head["wall"]),
             "| decided | %.0f %% | %.0f %% |" % (100 * base["decided"], 100 * head["decided"]), "",
             "## Flags", ""]
    lines += ["- %s %s: %s" % f for f in flags] or ["- none"]
    lines += ["", "## Characters vs reference (score)", "", "| character | base | head |", "|---|---|---|"]
    for who in sorted(set(base["balance"]) | set(head["balance"])):
        lines.append("| %s | %.2f | %.2f |" % (who, base["balance"].get(who, float("nan")), head["balance"].get(who, float("nan"))))
    lines += ["", "## Incidents per game", "", "| kind | base | head |", "|---|---|---|"]
    for kind in sorted(set(base["incidents"]) | set(head["incidents"]), key=lambda k: -head["incidents"].get(k, 0)):
        lines.append("| %s | %.2f | %.2f |" % (kind, base["incidents"].get(kind, 0), head["incidents"].get(kind, 0)))
    return "\n".join(lines) + "\n"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("base")
    ap.add_argument("head")
    ap.add_argument("out")
    ap.add_argument("--config", default=os.path.join(TOOL, "configs", "guard.json"))
    ap.add_argument("--procs", type=int, default=None)
    ap.add_argument("--cache", default=None)
    a = ap.parse_args()
    cfg = json.load(open(a.config))
    procs = a.procs or cfg.get("procs", 4)
    cache = os.path.abspath(a.cache or os.path.join(a.out, "..", "_cache"))
    subprocess.run(["git", "-C", GIT_ROOT, "fetch", "-q", "origin"], capture_output=True)  # best effort: origin/* refs up to date
    base_sha, head_sha = sha_of(a.base), sha_of(a.head)
    try:
        base = play(base_sha, cfg, cache, procs)
        head = play(head_sha, cfg, cache, procs)
    finally:
        prune(cache)
    flags = compare(base, head)
    os.makedirs(a.out, exist_ok=True)
    text = report(base_sha, head_sha, base, head, flags)
    open(os.path.join(a.out, "guard.md"), "w").write(text)
    json.dump({"base": base_sha, "head": head_sha, "base_summary": base, "head_summary": head, "flags": flags},
              open(os.path.join(a.out, "guard.json"), "w"), indent=1)
    print(text)
    sys.exit(1 if any(f[0] == "red" for f in flags) else 0)


if __name__ == "__main__":
    try:
        main()
    except Exception as e:  # noqa: BLE001 - a broken run is exit 2, apart from a red verdict (1)
        print("guard failed: %s" % e, file=sys.stderr)
        sys.exit(2)
