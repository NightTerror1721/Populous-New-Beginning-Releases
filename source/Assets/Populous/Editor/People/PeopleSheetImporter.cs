using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BinJson2;
using Populous.Conversion;
using Populous.Conversion.People;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Editor.Graphics;
using Populous.Editor.Import;
using Populous.Formats.Animations;

namespace Populous.Editor.People
{
    /// <summary>
    /// <c>Populous &gt; Import &gt; People</c> (plan F5.5, D20): every animation entry of the original composed for its look
    /// (one sheet + shade mask for every tribe, one per design for the shaman: plan F19.4.3), written as PNG sheets under
    /// <c>Art/People</c>, with <c>people.json</c> and a report
    /// (<c>tribes.json</c> is hand-written content since plan F19.4: each tribe's default look). All or nothing: nothing is written when a file is missing or the art is over <see cref="MaxTotalBytes"/>.
    /// </summary>
    internal static class PeopleSheetImporter
    {
        /// <summary>Folder the manifest paths are relative to.</summary>
        public const string AssetsRoot = "Assets/Populous";

        /// <summary>Folder of the generated sheets.</summary>
        public const string ArtFolder = AssetsRoot + "/Art/People";

        /// <summary>Where the report goes (a review aid, not content).</summary>
        public const string ReportPath = "Temp/Populous/PeopleImportReport.md";

        /// <summary>Above this the import stops and the size is decided with Krampus (plan F5.5, risks).</summary>
        public const long MaxTotalBytes = 150L * 1024 * 1024;

        /// <summary>Largest sheet side the texture import settings keep (sheet and mask must stay texel for texel).</summary>
        public const int MaxSheetSide = 2048;

        /// <summary>What an import produced.</summary>
        internal sealed class Result
        {
            public PeopleImportPlan Plan;
            public IReadOnlyList<ComposedClip> Clips;
            public PeopleAppearance People;
            public long TotalBytes;
            public int SheetCount;
            public string Report;
            public bool Written;
        }

        /// <summary>Composes, encodes and writes the sheets and manifests; the report says what happened.</summary>
        public static Result Run(string install, GameDefinitions definitions)
        {
            PeopleConverter converter = PeopleConverter.Read(new OriginalFolder(install));
            var result = new Result { Plan = converter.Plan, Clips = converter.Clips };
            result.People = PeopleConverter.BuildManifest(result.Clips, definitions, ReadPoseClips());
            var writer = new ContentFileWriter();
            var produced = new HashSet<string>(StringComparer.Ordinal);
            foreach (ComposedClip clip in result.Clips)
            {
                if (clip.SheetWidth > MaxSheetSide || clip.SheetHeight > MaxSheetSide)
                {
                    // The import settings cap textures at this size: a larger sheet and its mask would be shrunk out of step.
                    throw new InvalidOperationException(clip.Source.Look + "/" + clip.Source.Clip + ": sheet " + clip.SheetWidth + " × "
                        + clip.SheetHeight + " is over " + MaxSheetSide + " pixels");
                }

                foreach (PeopleSheet sheet in converter.SheetsOf(clip))
                {
                    Add(AssetsRoot + "/" + sheet.Path, sheet.Image);
                    result.SheetCount++;
                    if (sheet.Mask != null)
                    {
                        Add(AssetsRoot + "/" + sheet.MaskPath, sheet.Mask);
                    }
                }
            }

            void Add(string path, ImageData image)
            {
                byte[] png = PngEncoder.EncodeOrKeep(path, image);
                writer.AddBytes(path, png);
                produced.Add(Path.GetFullPath(path));
                result.TotalBytes += png.Length;
            }

            if (result.TotalBytes <= MaxTotalBytes)
            {
                writer.AddText(ContentPaths.AppearanceFile(ContentPaths.SourceRoot, ContentPaths.PeopleAppearanceName),
                    AppearanceSerializer.ToJson(result.People));
                foreach (string path in writer.Paths)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                }

                writer.Commit();
                DeleteStaleSheets(produced);
                result.Written = true;
            }

            result.Report = BuildReport(result);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? ".");
            File.WriteAllText(ReportPath, result.Report);
            return result;
        }

        /// <summary>
        /// The <c>poseClips</c> rows of the <c>people.json</c> on disk (hand-written content: which clip each pose shows), kept
        /// when the manifest is written again; null when there is no file or no rows.
        /// </summary>
        public static IReadOnlyList<PoseClipDefinition> ReadPoseClips()
        {
            string path = ContentPaths.AppearanceFile(ContentPaths.SourceRoot, ContentPaths.PeopleAppearanceName);
            return File.Exists(path) ? AppearanceSerializer.PoseClipsFromJson(File.ReadAllText(path), ContentTrust.Official) : null;
        }

        private static string BuildReport(Result result)
        {
            var text = new StringBuilder();
            text.Append("# People import\n\n");
            text.Append(result.Written ? "Written.\n\n" : "**Not written**: the art is over the size limit.\n\n");
            int entries = 0;
            int lowIndex = 0;
            int empty = 0;
            int shortLoops = 0;
            long masked = 0;
            foreach (ComposedClip clip in result.Clips)
            {
                masked += clip.MaskedPixels;
                entries += clip.Source.Entries.Count;
                lowIndex += clip.LowIndexPixels;
                empty += clip.IsEmpty ? 1 : 0;
                shortLoops += clip.ShortDirections;
            }

            text.Append("- Animation entries imported: ").Append(entries).Append(" of ").Append(OriginalPersonAnimations.EntryCount).Append('\n');
            text.Append("- Animal entries skipped (no drawings of their own): ").Append(result.Plan.CreatureEntries.Count).Append('\n');
            text.Append("- Looks: ").Append(result.People.Looks.Count).Append(", clips: ").Append(result.Clips.Count).Append('\n');
            text.Append("- Unclassified animations: ").Append(result.Plan.UnclassifiedAnimations.Count).Append(" (")
                .Append(string.Join(", ", result.Plan.UnclassifiedAnimations)).Append(")\n");
            text.Append("- Sheets: ").Append(result.SheetCount).Append(", total ")
                .Append((result.TotalBytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture)).Append(" MB\n");
            text.Append("- Empty clips: ").Append(empty).Append("; directions with a shorter loop (repeated): ").Append(shortLoops).Append('\n');
            text.Append("- Tribe-shade pixels in the masks: ").Append(masked).Append('\n');
            text.Append("- Drawn pixels with a palette index below 128 (Research §5): ").Append(lowIndex).Append('\n');
            if (result.Plan.Notes.Count > 0)
            {
                text.Append("\n## Notes\n\n");
                foreach (string note in result.Plan.Notes)
                {
                    text.Append("- ").Append(note).Append('\n');
                }
            }

            text.Append("\n## Clips\n\n| Look | Clip | Entries | Frames | Cell | Pivot | Pace |\n| --- | --- | --- | --- | --- | --- | --- |\n");
            foreach (ComposedClip clip in result.Clips)
            {
                text.Append("| ").Append(clip.Source.Look).Append(" | ").Append(clip.Source.Clip).Append(" | ");
                var names = new List<string>();
                foreach (int entry in clip.Source.Entries)
                {
                    names.Add(entry + " " + OriginalPersonAnimations.OriginalNameOf(entry));
                }

                text.Append(names.Count == 0 ? "animation " + clip.Source.Animation : string.Join(", ", names)).Append(" | ")
                    .Append(clip.FramesPerDirection).Append(" | ").Append(clip.CellWidth).Append('×').Append(clip.CellHeight).Append(" | ")
                    .Append(clip.PivotX).Append(", ").Append(clip.PivotY).Append(" | ").Append(clip.Source.TurnsPerFrame).Append(" |\n");
            }

            return text.ToString();
        }

        private static void DeleteStaleSheets(HashSet<string> produced)
        {
            if (!Directory.Exists(ArtFolder))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(ArtFolder, "*.png", SearchOption.AllDirectories))
            {
                if (!produced.Contains(Path.GetFullPath(file)))
                {
                    File.Delete(file);
                    if (File.Exists(file + ".meta"))
                    {
                        File.Delete(file + ".meta");
                    }
                }
            }
        }
    }
}
