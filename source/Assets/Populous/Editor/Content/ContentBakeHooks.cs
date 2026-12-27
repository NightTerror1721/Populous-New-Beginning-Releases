using Populous.Editor.Appearance;
using Populous.Editor.Import;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Populous.Editor.Content
{
    /// <summary>
    /// Keeps the baked content in step with its sources: every player build bakes everything, and entering Play mode
    /// bakes the sources that changed since their last bake. The generated folder is not in git.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class ContentBakeHooks : IPreprocessBuildWithReport
    {
        static ContentBakeHooks()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <inheritdoc />
        public int callbackOrder => 0;

        /// <inheritdoc />
        public void OnPreprocessBuild(BuildReport report)
        {
            ContentBaker.BakeAll(ContentPaths.SourceRoot, ContentPaths.BakedRoot);
            AssetDatabase.Refresh();
            BuiltInAppearanceAssetsBuilder.Rebuild();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            int baked = ContentBaker.BakeAll(ContentPaths.SourceRoot, ContentPaths.BakedRoot, onlyStale: true).Count;
            if (baked > 0)
            {
                AssetDatabase.Refresh();
                Debug.Log("Baked " + baked + " changed content files before Play.");
            }
        }
    }
}
