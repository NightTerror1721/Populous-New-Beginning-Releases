using UnityEditor;
using UnityEngine;

namespace Populous.Editor.People
{
    /// <summary>
    /// Import settings of every people sheet (<c>Art/People</c>): pixel-exact (point filtering, no mipmaps, no compression,
    /// no resizing), sRGB, alpha from the PNG, clamped. Set here so the 1,000+ sheets need no per-file setup.
    /// </summary>
    internal sealed class PeopleTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(PeopleSheetImporter.ArtFolder + "/", System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            if (Populous.Editor.Graphics.ShadeMaskTextures.IsMask(assetPath))
            {
                Populous.Editor.Graphics.ShadeMaskTextures.Apply(importer);
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
        }
    }
}
