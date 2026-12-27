// "make" command: the level a skirmish on a generated map plays, through the same builder as the game's skirmish screen.
// AiLeague make <out.json> <type> <size> <tribes> <seed> [land=.. relief=.. rough=.. mountains=.. terraces=.. trees=.. clumping=.. wild=..] [--repo DIR]
// Prints one line: the generator's own measures per tribe (territory, buildable, trees, wild, steps to the nearest rival).
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Populous.Core.Spatial;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Skirmish;

static class MapMaker
{
    public static int Run(string[] args, string repo)
    {
        if (args.Length < 6) throw new ArgumentException("make <out.json> <type> <size> <tribes> <seed> [knob=value]...");
        string content = Path.Combine(repo, "Assets/Populous/Content");
        var definitions = DefinitionsSerializer.FromJson(File.ReadAllText(Path.Combine(content, "Definitions/game.json")), ContentTrust.Official);
        var types = MapTypeCatalogSerializer.FromJson(File.ReadAllText(Path.Combine(content, "Generation/map-types.json")), ContentTrust.Official);
        int tribes = Int(args[4]);
        var spec = new ProceduralMapSpec.Builder { TypeId = args[2], Size = (MapSize)Int(args[3]), Tribes = tribes, Seed = ulong.Parse(args[5], CultureInfo.InvariantCulture) };
        foreach (string knob in args.Skip(6).TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal))) Set(spec, knob);

        var seats = new SkirmishSeat[tribes];
        for (int i = 0; i < tribes; i++) seats[i] = new SkirmishSeat.Builder(i + 1) { Control = SeatControl.Computer, Site = i }.Build();
        var setup = new SkirmishSetup.Builder
        {
            Map = SkirmishMapSource.FromSpec(spec.Build()), Seats = seats, Availability = new SkirmishAvailability(LevelAssembler.Spells, LevelAssembler.Buildings),
        }.Build();
        GeneratedMap map = ProceduralMapGenerator.Generate(SkirmishLevelBuilder.ProceduralSpec(setup, definitions), types, HeadSpell.Pool(definitions.Spells));
        LevelDefinition level = SkirmishLevelBuilder.Build(setup, map.Level, spec.Seed, definitions).Level;
        File.WriteAllText(args[1], LevelSerializer.ToJson(level));
        Console.WriteLine(Path.GetFileNameWithoutExtension(args[1]) + " " + string.Join(" | ", map.Report.Tribes.Select(m =>
            "terr " + m.Territory + " build " + m.Buildable + " trees " + m.Trees + " wild " + m.Wild + " rival " + m.RivalSteps)));
        return 0;
    }

    static int Int(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    static void Set(ProceduralMapSpec.Builder spec, string knob)
    {
        int eq = knob.IndexOf('=');
        if (eq <= 0) throw new ArgumentException("map knob \"" + knob + "\" is not name=value");
        int value = Int(knob.Substring(eq + 1));
        switch (knob.Substring(0, eq))
        {
            case "land": spec.LandPercent = value; break;
            case "relief": spec.Relief = value; break;
            case "rough": spec.Roughness = value; break;
            case "mountains": spec.Mountains = value; break;
            case "terraces": spec.Terraces = value; break;
            case "trees": spec.TreesPercent = value; break;
            case "clumping": spec.Clumping = value; break;
            case "wild": spec.WildPercent = value; break;
            default: throw new ArgumentException("unknown map knob " + knob);
        }
    }
}
