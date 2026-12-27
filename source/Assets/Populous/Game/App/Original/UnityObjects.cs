using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>Destroys what a pack's source made, in play and in edit-mode tests.</summary>
    internal static class UnityObjects
    {
        public static void Destroy(Object made)
        {
            if (made == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(made);
            }
            else
            {
                Object.DestroyImmediate(made);
            }
        }
    }
}
