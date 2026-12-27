using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Populous.Editor.Build
{
    /// <summary>
    /// Unity's performance test package writes the PC's build settings into <c>Resources</c> before every build: they do not go in the
    /// shareable one.
    /// </summary>
    internal sealed class PerformanceTestFiles : IPreprocessBuildWithReport
    {
        private static readonly string[] Files = { "Assets/Resources/PerformanceTestRunInfo.json", "Assets/Resources/PerformanceTestRunSettings.json" };

        /// <inheritdoc/>
        public int callbackOrder => int.MaxValue; // after the package's

        /// <inheritdoc/>
        public void OnPreprocessBuild(BuildReport report)
        {
            if (!ShareableStaging.IsActive)
            {
                return;
            }

            foreach (string file in Files)
            {
                AssetDatabase.DeleteAsset(file);
            }
        }
    }
}
