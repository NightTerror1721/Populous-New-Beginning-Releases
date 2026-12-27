using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Levels;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Editor.Models;
using Populous.Formats.Import;

namespace Populous.Editor.Import
{
    /// <summary>
    /// Converts the original install into our JSON content: <c>Definitions/game.json</c> and
    /// <c>Levels/*.json</c> (<see cref="LevelConverter"/>). Pure file work (no Unity API), so the tests run it on
    /// temporary folders. An import is all or nothing: if any file fails, nothing is written.
    /// </summary>
    internal sealed class OriginalContentImporter
    {
        private readonly LevelConverter _levels;

        /// <summary>An importer reading from <paramref name="installRoot"/>.</summary>
        public OriginalContentImporter(string installRoot)
        {
            _levels = new LevelConverter(new OriginalFolder(installRoot), BuildingStyleBank.Read());
        }

        /// <summary>
        /// Imports the multiplayer levels into <paramref name="contentRoot"/>/<c>Levels/</c> (the definitions are read, not
        /// written). A level that does not import is left out, its earlier file (if any) removed, and listed in
        /// <paramref name="skipped"/> with the reason; the rest are written together. Returns one report per generated file, keyed by its path.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, ImportReport>> ImportMultiplayer(string contentRoot, List<string> skipped = null)
        {
            var reports = new List<KeyValuePair<string, ImportReport>>();
            var writer = new ContentFileWriter();
            GameDefinitions definitions = _levels.ReadDefinitions(new ImportReport());
            string tutorial = ContentPaths.LevelFile(contentRoot, LevelConverter.MultiplayerId(LevelConverter.TutorialLevel));
            if (File.Exists(tutorial))
            {
                File.Delete(tutorial); // an earlier import's copy: the tutorial is no skirmish map
                File.Delete(tutorial + ".meta");
            }

            foreach (int number in _levels.FindMultiplayer())
            {
                var report = new ImportReport();
                LevelDefinition level;
                try
                {
                    level = _levels.ReadMultiplayer(number, definitions, report);
                }
                catch (Exception e)
                {
                    // No stale copy of an earlier import stays behind: the game would keep loading it.
                    string stale = ContentPaths.LevelFile(contentRoot, LevelConverter.MultiplayerId(number));
                    if (File.Exists(stale))
                    {
                        File.Delete(stale);
                        File.Delete(stale + ".meta");
                    }

                    skipped?.Add("levl2" + number.ToString("D3") + ": " + e.Message + (File.Exists(stale) ? string.Empty : " (earlier copy removed)"));
                    continue;
                }

                string path = ContentPaths.LevelFile(contentRoot, level.Id);
                writer.AddText(path, LevelSerializer.ToJson(level));
                reports.Add(new KeyValuePair<string, ImportReport>(path, report));
            }

            writer.Commit();
            return reports;
        }

        /// <summary>
        /// Imports the definitions and the 25 campaign levels into <paramref name="contentRoot"/> (the folder that holds
        /// <c>Levels/</c> and <c>Definitions/</c>). Returns one report per generated file, keyed by its path.
        /// </summary>
        /// <exception cref="Exception">Any failure; nothing has been written then.</exception>
        public IReadOnlyList<KeyValuePair<string, ImportReport>> ImportCampaign(string contentRoot)
        {
            var reports = new List<KeyValuePair<string, ImportReport>>();
            var writer = new ContentFileWriter();

            var definitionsReport = new ImportReport();
            GameDefinitions definitions = _levels.ReadDefinitions(definitionsReport);
            string definitionsPath = ContentPaths.DefinitionsFile(contentRoot);
            writer.AddText(definitionsPath, DefinitionsSerializer.ToJson(definitions));
            reports.Add(new KeyValuePair<string, ImportReport>(definitionsPath, definitionsReport));

            for (int number = 1; number <= LevelConverter.CampaignLevels; number++)
            {
                var report = new ImportReport();
                LevelDefinition level;
                try
                {
                    level = _levels.ReadCampaign(number, definitions, report);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException("campaign level " + number + " failed to import, nothing was written: " + e.Message, e);
                }

                string path = ContentPaths.LevelFile(contentRoot, level.Id);
                writer.AddText(path, LevelSerializer.ToJson(level));
                reports.Add(new KeyValuePair<string, ImportReport>(path, report));
            }

            writer.Commit();
            return reports;
        }
    }
}
