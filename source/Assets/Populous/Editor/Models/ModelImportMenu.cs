using System;
using Populous.Editor.Appearance;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Models
{
    /// <summary>Menu <c>Populous &gt; Import &gt; Models</c>.</summary>
    internal static class ModelImportMenu
    {
        [MenuItem("Populous/Import/Models (all banks and world atlases)")]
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
                ModelImporter.Result result = ModelImporter.Run(install);
                EditorUtility.DisplayProgressBar("Populous", "Importing the atlases…", 0.9f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                BuiltInAppearanceAssetsBuilder.Rebuild();
                Debug.Log("Models imported: " + result.MeshCount + " meshes, " + result.AtlasCount + " atlases. Report: "
                    + ModelImporter.ReportPath + "\n" + result.Report);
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
