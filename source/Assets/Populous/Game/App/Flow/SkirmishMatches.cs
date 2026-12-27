using Populous.App.Content;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Skirmish;

namespace Populous.App.Flow
{
    /// <summary>
    /// Builds the level of a skirmish setup in the app (plan F19.5.7): reads the source level from the baked content, or
    /// generates the procedural map (F19.6) with the setup's teams and terrain advantages, then runs
    /// <see cref="SkirmishLevelBuilder"/>. The match start and a replay call the same code, so both get the same level.
    /// </summary>
    public static class SkirmishMatches
    {
        /// <summary>The source level of <paramref name="setup"/> (its sites in seat-independent order).</summary>
        public static LevelDefinition Source(SkirmishSetup setup, GameDefinitions definitions)
        {
            if (!setup.Map.IsProcedural)
            {
                return BakedContentReader.ReadLevel(setup.Map.LevelId);
            }

            ProceduralMapSpec spec = SkirmishLevelBuilder.ProceduralSpec(setup, definitions);
            return ProceduralMapGenerator.Generate(spec, BakedContentReader.ReadMapTypes(), HeadSpell.Pool(definitions.Spells)).Level;
        }

        /// <summary>The level and AI seats of <paramref name="setup"/> for match seed <paramref name="seed"/>.</summary>
        public static SkirmishBuild Build(SkirmishSetup setup, GameDefinitions definitions, ulong seed) =>
            SkirmishLevelBuilder.Build(setup, Source(setup, definitions), seed, definitions);
    }
}
