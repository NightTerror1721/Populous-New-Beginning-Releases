using System;
using System.IO;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Editor.Import;

namespace Populous.Editor.Build
{
    /// <summary>
    /// Takes what came from the original out of a build's loose files (plan F18.5.8): the videos, the maps, and the shapes inside the
    /// definitions. The project's own streaming assets are not touched.
    /// </summary>
    internal static class ShareableContent
    {
        private const string ContentFolder = "Content/";

        /// <summary>Does it to the build whose streaming assets are in <paramref name="streaming"/>.</summary>
        public static void Strip(string streaming, ProvenanceMap map)
        {
            foreach (string file in Directory.GetFiles(streaming, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(streaming.Length).Replace('\\', '/').TrimStart('/');
                if (relative.StartsWith(ProvenanceGate.BundleFolder + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (map.IsBanned(SourceOf(relative)))
                {
                    File.Delete(file);
                    DeleteIfEmpty(Path.GetDirectoryName(file));
                }
                else if (IsDefinitions(relative))
                {
                    GameDefinitions whole = DefinitionsSerializer.FromBinary(File.ReadAllBytes(file), ContentTrust.Official);
                    File.WriteAllBytes(file, DefinitionsSerializer.ToBinary(PlaceholderGeometry.Strip(whole)));
                }
            }
        }

        /// <summary>The project file a build's <paramref name="relative"/> file (from its streaming assets) was made from.</summary>
        public static string SourceOf(string relative) => relative.StartsWith(ContentFolder, StringComparison.Ordinal)
            ? ContentPaths.SourceRoot + "/" + Path.ChangeExtension(relative.Substring(ContentFolder.Length), ContentPaths.SourceExtension)
            : "Assets/StreamingAssets/" + relative;

        /// <summary>True for the baked definitions.</summary>
        public static bool IsDefinitions(string relative) =>
            relative.StartsWith(ContentFolder + ContentPaths.DefinitionsFolder + "/", StringComparison.Ordinal);

        private static void DeleteIfEmpty(string folder)
        {
            if (Directory.GetFileSystemEntries(folder).Length == 0)
            {
                Directory.Delete(folder);
            }
        }
    }
}
