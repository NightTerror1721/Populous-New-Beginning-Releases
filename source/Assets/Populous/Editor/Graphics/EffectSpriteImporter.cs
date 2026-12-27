using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Sprites;
using Populous.Editor.Import;
using Populous.Presentation.Effects;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Effect sprites</c> (plan F10.3): the frames and the manifest of
    /// <see cref="EffectSpriteConverter"/> as point-filtered textures in <c>Resources/Fx/Effects</c>.
    /// </summary>
    internal static class EffectSpriteImporter
    {
        [MenuItem("Populous/Import/Effect sprites")]
        public static void Import()
        {
            EffectSpriteConverter converted = EffectSpriteConverter.Read(new OriginalFolder(OriginalInstallSettings.Path));
            var manifest = new ContentFileWriter();
            manifest.AddText(ConvertedImageWriter.AssetsRoot + EffectSpriteConverter.ManifestPath, converted.Manifest);
            manifest.Commit();
            IReadOnlyList<string> written = ConvertedImageWriter.Write(converted.Images, new[] { EffectSpriteConverter.Folder });
            ConvertedImageWriter.Configure(written, (path, importer) =>
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.isReadable = IsTintSource(path); // F19.4.5: tinted per colour on the CPU at match start
            });

            foreach (string note in converted.Notes)
            {
                Debug.LogWarning("Effect sprites: " + note);
            }

            Debug.Log("Effect sprites: " + written.Count + " frames written to " + EffectSpriteConverter.Folder);
        }

        // A frame of a tinted family's source strip (EffectSpriteSet.TintSource: <family>-1-NN.png).
        internal static bool IsTintSource(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            foreach (string family in EffectSpriteSet.TintedFamilies)
            {
                string source = EffectSpriteSet.TintSource(family) + "-";
                if (name.Length == source.Length + 2 && name.StartsWith(source, StringComparison.Ordinal)
                    && char.IsDigit(name[name.Length - 1]) && char.IsDigit(name[name.Length - 2]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
