using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Populous.Editor.Build
{
    /// <summary>
    /// The scenes of a shareable build without their references to the original's assets (plan F18.5.8). Unity gives it a copy of
    /// each scene as it builds it; the files are not touched.
    /// </summary>
    internal sealed class ShareableScenes : IProcessSceneWithReport
    {
        /// <inheritdoc/>
        public int callbackOrder => 0;

        /// <inheritdoc/>
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !ShareableStaging.IsActive)
            {
                return; // Play mode comes here too
            }

            var stripper = new ReferenceStripper(ProvenanceMap.Load());
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component != null)
                    {
                        stripper.Strip(component);
                    }
                }
            }
        }
    }
}
