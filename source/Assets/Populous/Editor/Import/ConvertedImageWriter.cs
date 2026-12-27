using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Editor.Graphics;
using UnityEditor;

namespace Populous.Editor.Import
{
    /// <summary>
    /// Saves a converter's pictures as the project's PNG assets. Pictures that did not change keep their file (and every one
    /// its GUID), so importing again changes nothing; PNGs of an earlier import that are no longer made go away.
    /// </summary>
    internal static class ConvertedImageWriter
    {
        /// <summary>The project folder the converters' paths are relative to.</summary>
        public const string AssetsRoot = "Assets/Populous/";

        /// <summary>Writes <paramref name="images"/> and imports them; their project paths, in order.</summary>
        /// <param name="images">The pictures.</param>
        /// <param name="ownedFolders">The folders, relative to <see cref="AssetsRoot"/>, whose PNGs are all this import's.</param>
        public static IReadOnlyList<string> Write(IEnumerable<ConvertedImage> images, IEnumerable<string> ownedFolders)
        {
            var writer = new ContentFileWriter();
            foreach (ConvertedImage image in images)
            {
                string path = AssetsRoot + image.Path;
                writer.AddBytes(path, PngEncoder.EncodeOrKeep(path, image.Image));
            }

            var paths = new List<string>(writer.Paths);
            var made = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
            writer.Commit();
            foreach (string folder in ownedFolders)
            {
                if (!Directory.Exists(AssetsRoot + folder))
                {
                    continue;
                }

                foreach (string file in Directory.GetFiles(AssetsRoot + folder, "*.png"))
                {
                    string path = file.Replace(Path.DirectorySeparatorChar, '/');
                    if (!made.Contains(path))
                    {
                        AssetDatabase.DeleteAsset(path);
                    }
                }
            }

            AssetDatabase.Refresh();
            return paths;
        }

        /// <summary>Sets the import settings of the textures at <paramref name="paths"/>: uncompressed, clamped, no mipmaps or resizing, then <paramref name="configure"/>.</summary>
        public static void Configure(IEnumerable<string> paths, Action<string, TextureImporter> configure)
        {
            foreach (string path in paths)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                    configure(path, importer);
                    importer.SaveAndReimport();
                }
            }
        }
    }
}
