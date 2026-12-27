using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// The shade masks written next to people sheets and model atlases (plan F19.4.3): "&lt;name&gt;.mask.png", the
    /// <c>TribeShadeMask</c> byte in red. Imported as one linear channel, texel-exact.
    /// </summary>
    internal static class ShadeMaskTextures
    {
        /// <summary>File name ending of a mask.</summary>
        public const string Suffix = Populous.Conversion.ShadeMaskFiles.Suffix;

        /// <summary>True for a mask's asset path.</summary>
        public static bool IsMask(string assetPath) => assetPath.EndsWith(Suffix, System.StringComparison.OrdinalIgnoreCase);

        /// <summary>Single channel (red), linear, point filtered, no mipmaps, uncompressed, clamped, at its own size.</summary>
        public static void Apply(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.SingleChannel;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            importer.SetTextureSettings(settings);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
        }
    }
}
