using System;
using System.Threading;
using Populous.Conversion.Levels;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Formats.Import;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>
    /// The definitions with the original's geometry and every map (<see cref="LevelConverter"/>), baked, by their paths in the
    /// game's content.
    /// </summary>
    public sealed class LevelsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Levels;

        /// <inheritdoc/>
        public int Weight => 5;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            var levels = new LevelConverter(sources.Files, sources.BuildingStyles);
            var report = new ImportReport();
            GameDefinitions definitions = levels.ReadDefinitions(report);
            sources.Note(report.Warnings);
            writer.Data(DefinitionsKey, DefinitionsSerializer.ToBinary(definitions));
            for (int number = 1; number <= LevelConverter.CampaignLevels; number++)
            {
                cancel.ThrowIfCancellationRequested();
                Write(writer, levels.ReadCampaign(number, definitions, new ImportReport()));
            }

            foreach (int number in levels.FindMultiplayer())
            {
                cancel.ThrowIfCancellationRequested();
                LevelDefinition level;
                try
                {
                    level = levels.ReadMultiplayer(number, definitions, new ImportReport());
                }
                catch (Exception e)
                {
                    // Anybody can add maps to the folder: a bad one must not cost the player the rest.
                    sources.Note(LevelConverter.MultiplayerId(number) + ": " + e.Message);
                    continue;
                }

                Write(writer, level);
            }
        }

        /// <summary>Key of the definitions.</summary>
        public const string DefinitionsKey = "Content/Definitions/game.bjson";

        /// <summary>Key of level <paramref name="id"/>.</summary>
        public static string KeyOf(string id) => "Content/Levels/" + id + ".bjson";

        private static void Write(IPackWriter writer, LevelDefinition level) => writer.Data(KeyOf(level.Id), LevelSerializer.ToBinary(level));
    }
}
