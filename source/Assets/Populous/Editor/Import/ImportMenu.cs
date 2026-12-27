using System.Collections.Generic;
using System.IO;
using System.Text;
using Populous.Editor.Content;
using Populous.Formats.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Import
{
    /// <summary>Menu <c>Populous &gt; Import original content</c>: converts the original install into our JSON and bakes it.</summary>
    internal static class ImportMenu
    {
        private const string Root = "Populous/Import original content/";
        private const string ComparisonPath = "Temp/Populous/InstallComparison.md";

        [MenuItem(Root + "Import campaign and definitions")]
        private static void ImportCampaign()
        {
            string install = OriginalInstallSettings.Path;
            if (!OriginalInstallSettings.IsValid(install))
            {
                Debug.LogError("No original install at \"" + install + "\". Use " + Root + "Set original install folder… first.");
                return;
            }

            var importer = new OriginalContentImporter(install);
            IReadOnlyList<KeyValuePair<string, ImportReport>> reports = importer.ImportCampaign(ContentPaths.SourceRoot);
            Debug.Log(Summary(reports));
            var skipped = new List<string>();
            Debug.Log(Summary(importer.ImportMultiplayer(ContentPaths.SourceRoot, skipped)));
            foreach (string line in skipped)
            {
                Debug.LogWarning("Multiplayer level not imported: " + line);
            }

            ContentBaker.BakeAll(ContentPaths.SourceRoot, ContentPaths.BakedRoot);
            AssetDatabase.Refresh();
        }

        [MenuItem(Root + "Set original install folder…")]
        private static void SetInstallFolder()
        {
            string folder = EditorUtility.OpenFolderPanel("Populous: The Beginning install folder", OriginalInstallSettings.Path, string.Empty);
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            if (!OriginalInstallSettings.IsValid(folder))
            {
                Debug.LogError("\"" + folder + "\" has no levels/constant.dat; not saved.");
                return;
            }

            OriginalInstallSettings.Path = folder;
            Debug.Log("Original install folder set to \"" + folder + "\".");
        }

        /// <summary>Writes how another copy of the original differs from the one the assets are made from.</summary>
        [MenuItem(Root + "Compare with another copy…")]
        private static void CompareCopies()
        {
            string install = OriginalInstallSettings.Path;
            if (!OriginalInstallSettings.IsValid(install))
            {
                Debug.LogError("No original install at \"" + install + "\". Use " + Root + "Set original install folder… first.");
                return;
            }

            string other = EditorUtility.OpenFolderPanel("The other copy of the original", string.Empty, string.Empty);
            if (string.IsNullOrEmpty(other))
            {
                return;
            }

            InstallComparison result = InstallComparison.Compare(install, other);
            Directory.CreateDirectory(Path.GetDirectoryName(ComparisonPath) ?? ".");
            File.WriteAllText(ComparisonPath, result.Report());
            Debug.Log("Copies compared: " + result.Same + " files the same, " + result.Different.Count + " different, " + result.Missing.Count
                + " missing, " + result.Added.Count + " added. " + ComparisonPath);
        }

        /// <summary>One line per file, then its warnings and the counts that matter for review.</summary>
        internal static string Summary(IReadOnlyList<KeyValuePair<string, ImportReport>> reports)
        {
            var text = new StringBuilder();
            text.Append("Imported ").Append(reports.Count).Append(" files.\n");
            for (int i = 0; i < reports.Count; i++)
            {
                ImportReport report = reports[i].Value;
                text.Append(reports[i].Key).Append(": ")
                    .Append(report.Count(TranslationOutcome.Placement)).Append(" placements, ")
                    .Append(report.Count(TranslationOutcome.Feature)).Append(" features, ")
                    .Append(report.Count(TranslationOutcome.Skipped)).Append(" skipped, ")
                    .Append(report.Unmapped.Count).Append(" unmapped, ")
                    .Append(report.Warnings.Count).Append(" warnings\n");
                for (int w = 0; w < report.Warnings.Count; w++)
                {
                    text.Append("  - ").Append(report.Warnings[w]).Append('\n');
                }

                if (report.MissingDefinitions.Count > 0)
                {
                    text.Append("  missing definitions: ").Append(string.Join(", ", report.MissingDefinitions)).Append('\n');
                }

                if (report.UnusedConstants.Count > 0)
                {
                    text.Append("  constants no field reads yet: ").Append(string.Join(", ", report.UnusedConstants)).Append('\n');
                }
            }

            return text.ToString();
        }
    }
}
