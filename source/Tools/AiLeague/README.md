# AI self-play league

Headless AI-vs-AI matches of the real simulation (same hashes as Unity), rated on an Elo scale against fixed anchors,
with incident detectors and an evolutionary search over AI parameters. Not part of the game (Unity ignores `Tools/`).

| Path | What |
|---|---|
| `Sim/Sim.csproj` | Engine-free layers (BinJson2, Core Base/Data/Simulation/Formats/Scripting/AI) as netstandard2.1, compiled from `Assets/` |
| `Runner/` | `AiLeague` exe: one match + probes. `Recorder.cs` (tables), `NavProbe.cs` (movement episodes), `IncidentProbe.cs` (live detectors, building dumps), `WoodProbe.cs` (`wood.json`: per tribe wood taken, trees felled by activity; forest every 5 min) |
| `league/league.py` | Driver: `levels`, `run`, `rate`, `detect`, `check`, `evolve`, `view` (stdlib only, `python3 -I`) |
| `league/rating.py` | Bradley-Terry on the Elo scale from fractional scores + bootstrap 90 % CI |
| `league/detect.py` | Post-game detectors over the runner output; thresholds in `THRESHOLDS` |
| `configs/*.json` | `balanced-vs-characters` (L1), `character-matrix` (round robin), `expert-search` (evolve example) |

## Build and run
```
sudo apt-get install -y dotnet-sdk-8.0            # Windows: any SDK >= 8 builds it (SDK 10 + runtime 8 works)
dotnet build -c Release Tools/AiLeague/Runner
python3 -I Tools/AiLeague/league/league.py run Tools/AiLeague/configs/balanced-vs-characters.json Tools/AiLeague/runs/l1
python3 -I Tools/AiLeague/league/league.py check Tools/AiLeague/runs/l1 8      # determinism: replay 8 games without probes
python3 -I Tools/AiLeague/league/league.py evolve Tools/AiLeague/configs/expert-search.json Tools/AiLeague/runs/expert
```
One game by hand: `dotnet Runner/bin/Release/net8.0/AiLeague.dll <level.json> <seed> <minutes> <outDir> --seat balanced/192 --seat zealot/192/soldierShare=40`.
`--seat character/skill/genome` per AI tribe in order (`-` = drawn character / default skill); genome = Script-layer values.
`--norec --ticks N` replays to tick N and writes `hash.txt`; `--params-out F` writes the effective parameters and exits.
`--rules none|fog|los|both` plays with neither fog, exploration, line of sight or both; `--max-pop N` fixes the population limit.
`--study` adds the read-only probes of the 2026-12-26 study (`study_*.csv`: what each module waits for, attacks and how they travel, casts and
their effect, incursions, idle time, fog; same hashes as without it). `make <out.json> <type> <size> <tribes> <seed> [knob=value]...` writes a random map.
Analysis scripts and data of that study: project files, `sim-ia/estudio-2026-12-26/`.
Runs go under `Tools/AiLeague/runs/` (git-ignored). Every command resumes: a game whose folder holds `meta.json` and the same seat key is not replayed.

## Speed (60-min 1v1 game played to the end, 2026-12-18; decided games stop earlier)
| Machine | Parallel | Games/min | Wall per game |
|---|---|---|---|
| Cloud container, 4 cores | 4 | ~5-7 | ~35-46 s |
| Ryzen 7 9800X3D (8C/16T), Windows | 1 / 8 / 16 | 2.6 / 18 / 25 | 23 / 26 / 37 s |

Same world and AI hashes on both (multiplayer-094 s909 balanced/192 vs zealot/192 → 129b8d16 / 15ae59db).

## Config
| Key | Meaning |
|---|---|
| `minutes`, `procs`, `seeds[]` | game length, parallel games, seeds (each pairing plays every seed on every map, both sides) |
| `maps.train[]`, `maps.validate[]` | map names: repo level (`multiplayer-080`) or 1v1 trim (`multiplayer-110-1v1`, made in `OUT/levels/`) |
| `contestants[]`, `anchors[]` | `{id, character, skill, params{}}`; `schedule` `vs-anchors` (contestants x anchors) or `round-robin` (everyone) |
| `reference` | id pinned at Elo 0 (normally `balanced`) |
| `water_maps[]` | maps where `water_passive` is checked |
| `base`, `evolve{}` | search: base contestant; `generations, population, elites, sigma` (fraction of the gene range), `mutate_rate, crossover, promote_score, seed, genes[{id,min,max,start?}]` |

## Score and rating
Game score of seat 1: win 1, loss 0, otherwise people share at the end (`people_end`). Ratings: Bradley-Terry maximum
likelihood on the Elo scale (P = 1/(1+10^(-d/400))), reference at 0, weak prior (one draw vs a 0-rated ghost) so
all-win players stay finite; 90 % CI by 200 game resamples. Outputs: `ratings.csv`, `pairs.csv`, `report.md`.

## Evolve
(mu + lambda): elites + children (uniform crossover, Gaussian mutation, never a copy of an elite) play every anchor on
the train maps; the generation's best (`challenger`) plays the anchors and the `champion` on the validate maps and is
promoted when its head-to-head mean is >= `promote_score` with the lower 90 % bound > 0.5. Start = the base's effective
values (`--params-out`). State in `OUT/state.json` (resumable), one folder per generation.

## Incidents (`detect`, written by `run`)
`incidents.csv` (sorted by severity, with a `repro` command: replace `<out>`) and `incidents_summary.csv`.

| Group | Kinds | Source |
|---|---|---|
| movement | stuck_unit (nav episode >= 40 s; severe >= 120 s), failloop_unit, vehicle_stuck (no progress to goal in 60 s), vehicle_waiting (riders, still 60 s) | NavProbe, IncidentProbe |
| building | wasted_space (mean nearest own building >= 6 cells), far_building (> 3x median from centroid), contested_building (new building <= 6 cells from an enemy one) | buildings.csv |
| spells | mana_wasted (>= 3 min with every charge full), charge_unused (held 10 min), no_spells | IncidentProbe, tribes.json |
| attack | retreat_without_fight, retreat_while_winning (enemy deaths >= 1.5x own), engaged_no_raze, slow_defence (> 20 s or none, >= 5 hits), unclosed_win (>= 10 finishable min, game on time) | squads/defence.csv, tribes.json |
| strategy | late_surrender (>= 5 min below 25 % of the strongest), no_surrender (>= 10 min), early_surrender (>= 60 %), indecision (>= 12 goal changes in 10 min), task_fail_loop (>= 10 same kind+reason), idle_economy (>= 30 % idle braves), ai_stalled (>= 120 s no task), water_passive | timeline/ai/tasks.csv |
| technical | exception / crash, nondeterministic (`check`) | Program, check |

`view GAME_DIR [1]` (F19.7 P16): plays the game again (`--norec --replay --ticks end_tick`) into `GAME_DIR/view/replay.bjson`
(spectating, level inline) + `incidents.json` (this game's incidents; the viewer shows the kind, the file keeps detail); warns if the world hash
differs. In the viewer: debug panel, folder path, "Watch league game": the replay under the director, incidents as hotspots.

Not yet: snapshot saves of severe incidents for Unity (needs the AI genome in the save), FFA scoring, spell value per cast.

## Guard and nightly league (`league/guard.py`, L6)
`python3 -I league/guard.py BASE HEAD OUT [--config configs/guard.json] [--cache DIR] [--procs N]`: the same tanda
(`configs/guard.json`: balanced@192 vs the 10 characters @192, 5 maps incl. 083 water, both sides, 2 seeds, 30 min = 200 games,
~20 min a version on 4 cloud cores) on two git refs. Each ref = detached worktree `CACHE/src/<sha>` + its own runner;
games in `CACHE/runs/<sha>-<tanda hash>/` (played once per config, reused). `OUT/guard.md|json`, exit 1 on a red flag.

| check | red when (head vs base) |
|---|---|
| crash | any game crashed / never ended |
| determinism | any of `check_games` replays without probes gives another hash |
| speed | sim wall per game > +25 % |
| decided | decided share moved > 15 points and 2 SE (amber: only the points) |
| incident | a kind per game ×1.5 **and** +0.5 (amber: one of them, ≥ 0.25/game) |
| balance | a character's mean score vs `reference` moved > 0.12 and 2 SE (amber: only 0.12) |

Both seats run the same code, so a change shows as shifts in these numbers, not as head beating base.
PR guard: `guard.py origin/develop <pr-branch> OUT`. Nightly (replaces the 3-thread AI sim cycle): `guard.py
<previous nightly head> origin/develop /mnt/project-files/liga-autojuego/nightly/<date>`, skipped when develop did not move.
