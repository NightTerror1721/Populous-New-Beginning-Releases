using System;
using System.IO;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Editor.Appearance;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.People
{
    /// <summary>Menu <c>Populous &gt; Import &gt; People</c>.</summary>
    internal static class PeopleImportMenu
    {
        [MenuItem("Populous/Import/People (all looks, shade masks)")]
        private static void Import()
        {
            string install = OriginalInstallSettings.Path;
            if (!OriginalInstallSettings.IsValid(install))
            {
                Debug.LogError("No original install at \"" + install + "\". Set it first (Populous/Import original content).");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Populous", "Composing the people of the 8 tribes…", 0.3f);
                GameDefinitions definitions = DefinitionsSerializer.FromJson(
                    File.ReadAllText(ContentPaths.DefinitionsFile(ContentPaths.SourceRoot)), ContentTrust.Official);
                PeopleSheetImporter.Result result = PeopleSheetImporter.Run(install, definitions);
                if (!result.Written)
                {
                    Debug.LogError("People import NOT written: " + result.TotalBytes / (1024 * 1024) + " MB is over the limit. Report: "
                        + PeopleSheetImporter.ReportPath);
                    return;
                }

                EditorUtility.DisplayProgressBar("Populous", "Importing the sheets…", 0.7f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                BuiltInAppearanceAssetsBuilder.Rebuild();
                Debug.Log("People imported: " + result.SheetCount + " sheets, " + result.TotalBytes / 1024 + " KB. Report: "
                    + PeopleSheetImporter.ReportPath + "\n" + result.Report);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
