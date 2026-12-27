using System.Collections.Generic;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Content
{
    /// <summary>Menu <c>Populous &gt; Bake content</c>.</summary>
    internal static class ContentBakeMenu
    {
        [MenuItem("Populous/Bake content")]
        private static void Bake()
        {
            IReadOnlyList<string> written = ContentBaker.BakeAll(ContentPaths.SourceRoot, ContentPaths.BakedRoot);
            AssetDatabase.Refresh();
            Debug.Log("Baked " + written.Count + " changed content files into " + ContentPaths.BakedRoot + ".");
        }
    }
}
