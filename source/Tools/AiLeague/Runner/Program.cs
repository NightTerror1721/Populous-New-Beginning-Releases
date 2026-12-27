// AiLeague runner: one headless match of a level, every tribe played by the AI, watched by read-only probes.
// Usage: AiLeague <level.json> <seed> <minutes> <outDir> [--seat <character>/<skill>[/<id>=<v>,<id>=<v>...]]... [options]
//   --seat     one per AI tribe, in tribe order: character id or "-" (drawn at random), skill 0-255 or "-" (default),
//              then parameter values on the Script layer (the league's genome). Missing seats keep the defaults.
//   --sample N timeline sample every N seconds (60). --norec: no probes, writes hash.txt (determinism check).
//   --ticks N  play exactly N ticks (no early stop; with --norec, the end tick of a recorded game gives its hashes).
//   --params-out FILE  write the effective parameter values of every seat (JSON, after character, skill and genome)
//              and exit without playing: the league starts a search from these.
//   --rules none|fog|los|both  the level's fog rules: black fog (exploration), grey fog (line of sight); default: the level's.
//   --max-pop N  population limit of every tribe (0 = none; default: the level's, 200 when it says nothing).
//   --study    also StudyProbe's tables (study_*.csv: attacks, casts, visits to enemy land, idle time, posts, exploration).
//   --repo DIR repo checkout for Content/ (default: found above this program, or env REPO).
// AiLeague make <out.json> <type> <size> <tribes> <seed> [knob=value]...  writes a generated skirmish level (MapMaker.cs).
// Output in outDir: meta.json, tribes.json, timeline/events/tasks/squads/defence/counters/ai.csv (Recorder),
// nav_episodes.csv + nav_fails.csv (NavProbe), incidents.csv + buildings.csv (IncidentProbe), wood.json (WoodProbe). Exit 0 ok, 2 usage, 3 crash.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Populous.AI;
using Populous.AI.Parameters;
using Populous.Core.Diagnostics;
using Populous.Data.AI;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Timing;
using Populous.Simulation.Matches;

static class Program
{
    sealed class Seat
    {
        public string Character;
        public int Skill = -1;
        public List<(string Id, int Value)> Params = new List<(string, int)>();
    }

    static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception e) when (e is ArgumentException || e is FormatException || e is IndexOutOfRangeException || e is OverflowException
            || e is IOException || e is Populous.Data.Content.ContentFormatException)
        {
            Console.Error.WriteLine("usage error: " + e.Message);
            return 2;
        }
    }

    // Bad arguments (unknown character or parameter, malformed seat, option without value) throw before the match starts.
    static int Run(string[] args)
    {
        if (args.Length > 0 && args[0] == "make")
        {
            int at = Array.IndexOf(args, "--repo");
            return MapMaker.Run(args, at > 0 ? args[at + 1] : Environment.GetEnvironmentVariable("REPO") ?? FindRepo());
        }

        if (args.Length < 4)
        {
            Console.Error.WriteLine("AiLeague <level.json> <seed> <minutes> <outDir> [--seat char/skill[/id=v,..]]... [--sample N] [--norec] [--replay] [--rules none|fog|los|both] [--max-pop N] [--study] [--repo DIR]");
            return 2;
        }

        string levelPath = args[0];
        ulong seed = ulong.Parse(args[1], CultureInfo.InvariantCulture);
        int minutes = int.Parse(args[2], CultureInfo.InvariantCulture);
        string outDir = args[3];
        int sampleSeconds = 60;
        bool norec = false;
        bool replay = false;
        long exactTicks = -1;
        string paramsOut = null;
        LevelRules? fog = null;
        int maxPopulation = -1;
        bool study = false;
        string repo = Environment.GetEnvironmentVariable("REPO");
        var seats = new List<Seat>();
        for (int a = 4; a < args.Length; a++)
        {
            switch (args[a])
            {
                case "--seat": seats.Add(ParseSeat(args[++a])); break;
                case "--sample": sampleSeconds = int.Parse(args[++a], CultureInfo.InvariantCulture); break;
                case "--norec": norec = true; break;
                case "--replay": replay = true; break; // outDir/replay.bjson: the game watched in the viewer (F19.7 P16)
                case "--ticks": exactTicks = long.Parse(args[++a], CultureInfo.InvariantCulture); break;
                case "--rules": fog = ParseFog(args[++a]); break;
                case "--max-pop": maxPopulation = int.Parse(args[++a], CultureInfo.InvariantCulture); break;
                case "--study": study = true; break;
                case "--repo": repo = args[++a]; break;
                case "--params-out": paramsOut = args[++a]; break;
                default: Console.Error.WriteLine("unknown option " + args[a]); return 2;
            }
        }

        repo ??= FindRepo();
        string content = Path.Combine(repo, "Assets/Populous/Content");
        Directory.CreateDirectory(outDir);

        var defs = DefinitionsSerializer.FromJson(File.ReadAllText(Path.Combine(content, "Definitions/game.json")), ContentTrust.Official);
        var level = LevelSerializer.FromJson(File.ReadAllText(levelPath), ContentTrust.Official);
        if (fog != null)
        {
            level = WithFog(level, fog.Value);
        }

        var setup = new AiSetup(
                AiParameterCatalogSerializer.FromJson(File.ReadAllText(Path.Combine(content, "AI/parameters.json")), ContentTrust.Official),
                AiOpeningCatalogSerializer.FromJson(File.ReadAllText(Path.Combine(content, "AI/openings.json")), ContentTrust.Official),
                AiSkillCatalogSerializer.FromJson(File.ReadAllText(Path.Combine(content, "AI/difficulty.json")), ContentTrust.Official),
                AiCharacterCatalogSerializer.FromJson(File.ReadAllText(Path.Combine(content, "AI/characters.json")), ContentTrust.Official))
            .DrawCharacters().AddStandardModules(strategist: true).Validate();
        var extension = new AiExtension(setup, AiExtension.AllTribes(level));
        var match = MatchFactory.Create(
            new MatchSetup(level, defs, seed, TickRate.Default, false) { Extensions = new IMatchExtension[] { extension } }, NullLog.Instance);
        ApplySeats(setup, extension.System, seats);
        for (int i = 0; maxPopulation >= 0 && i < extension.System.Count; i++)
        {
            match.World.Tribes.SetMaxPopulation(extension.System.At(i).Tribe, maxPopulation);
        }

        if (paramsOut != null)
        {
            WriteParameters(setup, extension.System, paramsOut);
            return 0;
        }

        // The level goes inside the replay (a trimmed map is not baked); the AI is not needed to play it back: its orders are recorded.
        var replayRecorder = replay
            ? new Populous.Simulation.Replays.ReplayRecorder(match, "ai-league", spectating: true, inlineLevel: true)
            : null;
        Recorder rec = norec ? null : new Recorder(match, extension.System, outDir, sampleSeconds);
        NavProbe nav = norec ? null : new NavProbe(match, outDir);
        IncidentProbe incidents = norec ? null : new IncidentProbe(match, extension.System, outDir);
        WoodProbe wood = norec ? null : new WoodProbe(match, outDir);
        StudyProbe studies = study && !norec ? new StudyProbe(match, extension.System, outDir) : null;
        long maxTicks = exactTicks >= 0 ? exactTicks : (long)minutes * 60 * TickRate.DefaultTicksPerSecond;
        var sw = Stopwatch.StartNew();
        string end = "time";
        try
        {
            for (long t = 0; t < maxTicks; t++)
            {
                match.Step();
                rec?.OnTick();
                nav?.OnTick();
                incidents?.OnTick();
                wood?.OnTick();
                studies?.OnTick();
                match.Events.Clear();
                if (exactTicks < 0 && rec != null && rec.Finished)
                {
                    end = "decided";
                    break;
                }
            }
        }
        catch (Exception e)
        {
            end = "crash";
            incidents?.Write(match.View.Tick, "exception", 0, e.GetType().Name, -1, -1, 0, e.Message + " | " + e.StackTrace);
            Console.Error.WriteLine(e);
        }

        double wall = sw.Elapsed.TotalSeconds;
        if (replayRecorder != null)
        {
            File.WriteAllBytes(Path.Combine(outDir, "replay.bjson"),
                Populous.Data.Replays.ReplaySerializer.ToBinary(replayRecorder.Finish()));
        }

        uint worldHash = match.View.ComputeHash();
        uint aiHash = extension.System.ComputeHash();
        rec?.Finish(Path.GetFileNameWithoutExtension(levelPath), seed, minutes, end, wall, worldHash, aiHash);
        nav?.Finish(outDir);
        incidents?.Finish();
        wood?.Finish();
        studies?.Finish();
        if (norec)
        {
            File.WriteAllText(Path.Combine(outDir, "hash.txt"), string.Format(CultureInfo.InvariantCulture, "{0} {1:x8} {2:x8}\n", match.View.Tick, worldHash, aiHash));
        }

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} seed {1}: end {2} tick {3} world {4:x8} ai {5:x8} wall {6:F1}s",
            Path.GetFileName(levelPath), seed, end, match.View.Tick, worldHash, aiHash, wall));
        return end == "crash" ? 3 : 0;
    }

    static LevelRules ParseFog(string text)
    {
        switch (text)
        {
            case "none": return LevelRules.None;
            case "fog": return LevelRules.Exploration;
            case "los": return LevelRules.LineOfSight;
            case "both": return LevelRules.Exploration | LevelRules.LineOfSight;
            default: throw new ArgumentException("unknown fog rules " + text);
        }
    }

    static LevelDefinition WithFog(LevelDefinition l, LevelRules fog) =>
        new LevelDefinition(l.Id, l.Name, l.Description, l.World, l.TimeBase, l.Heights, l.Tribes, l.Camera, l.NoAccessCells, l.Placements, l.Markers, l.Availability,
            (l.Rules & ~(LevelRules.Exploration | LevelRules.LineOfSight)) | fog, l.Triggers, l.Scripts, l.Source, l.ModelSet);

    static Seat ParseSeat(string text)
    {
        string[] f = text.Split('/');
        var seat = new Seat { Character = f[0] == "-" ? null : f[0] };
        if (f.Length > 1 && f[1] != "-") seat.Skill = int.Parse(f[1], CultureInfo.InvariantCulture);
        if (f.Length > 2 && f[2].Length > 0)
        {
            foreach (string kv in f[2].Split(','))
            {
                int eq = kv.IndexOf('=');
                if (eq <= 0)
                {
                    throw new ArgumentException("seat genome entry \"" + kv + "\" is not id=value");
                }

                seat.Params.Add((kv.Substring(0, eq), int.Parse(kv.Substring(eq + 1), CultureInfo.InvariantCulture)));
            }
        }

        return seat;
    }

    // Character first (it clears and refills the Character layer), then skill (curves and the expert profile), then the
    // genome on the Script layer, which wins over both.
    static void ApplySeats(AiSetup setup, AiSystem ai, List<Seat> seats)
    {
        for (int i = 0; i < seats.Count && i < ai.Count; i++)
        {
            Seat seat = seats[i];
            TribeAi tribe = ai.At(i);
            if (seat.Character != null)
            {
                tribe.SetCharacter(setup.Characters.Find(seat.Character) ?? throw new ArgumentException("unknown character " + seat.Character));
            }

            if (seat.Skill >= 0)
            {
                tribe.SetSkill(seat.Skill);
            }

            foreach ((string id, int value) in seat.Params)
            {
                int index = setup.Catalog.IndexOf(id);
                if (index < 0)
                {
                    throw new ArgumentException("unknown parameter " + id);
                }

                tribe.Parameters.Set(index, AiParameterLayer.Script, value);
            }
        }
    }

    static void WriteParameters(AiSetup setup, AiSystem ai, string path)
    {
        var sb = new System.Text.StringBuilder("[\n");
        for (int t = 0; t < ai.Count; t++)
        {
            sb.Append("  {");
            for (int i = 0; i < setup.Catalog.Count; i++)
            {
                sb.Append(i == 0 ? "" : ", ").Append('"').Append(setup.Catalog[i].Id).Append("\": ")
                    .Append(ai.At(t).Parameters.Get(i).ToString(CultureInfo.InvariantCulture));
            }

            sb.Append(t + 1 < ai.Count ? "},\n" : "}\n");
        }

        File.WriteAllText(path, sb.Append("]\n").ToString());
    }

    static string FindRepo()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "Assets/Populous/Content")))
            {
                return dir;
            }
        }

        throw new DirectoryNotFoundException("repo not found above " + AppContext.BaseDirectory + ": pass --repo");
    }
}
