using Populous.Conversion.Models;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Models
{
    /// <summary>
    /// Import settings of the world model atlases (<c>Art/Models/Atlases</c>): texel-exact (point filtering, no mipmaps,
    /// no compression, no resizing), sRGB, alpha from the PNG (palette index 0), clamped.
    /// </summary>
    internal sealed class ModelTexturePostprocessor : AssetPostprocessor
    {
        private const string Folder = "Assets/Populous/" + ModelImportPlan.AtlasFolder + "/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal))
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
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
        }
    }
}
