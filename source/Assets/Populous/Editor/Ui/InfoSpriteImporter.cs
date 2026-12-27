using System;
using System.Collections.Generic;
using Populous.Conversion;
using Populous.Conversion.Sprites;
using Populous.Conversion.Texts;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Ui
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Info popup sprites</c> (plan F9.16): the pictures of <see cref="InfoSpriteConverter"/> as
    /// point-filtered textures, and the hover tooltips' texts of <see cref="TooltipTextConverter"/>.
    /// </summary>
    internal static class InfoSpriteImporter
    {
        [MenuItem("Populous/Import/Info popup sprites")]
        private static void Import()
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            var texts = new ContentFileWriter();
            foreach (KeyValuePair<string, string> text in TooltipTextConverter.Convert(files))
            {
                texts.AddText(ConvertedImageWriter.AssetsRoot + text.Key, text.Value);
            }

            texts.Commit();
            var notes = new List<string>();
            IReadOnlyList<string> written = ConvertedImageWriter.Write(InfoSpriteConverter.Convert(files, notes), InfoSpriteConverter.Folders);
            const string WorldView = ConvertedImageWriter.AssetsRoot + InfoSpriteConverter.WorldViewFolder;
            ConvertedImageWriter.Configure(written, (path, importer) =>
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.isReadable = path.StartsWith(WorldView, StringComparison.Ordinal); // copied into the globe's icon array
            });

            notes.ForEach(note => Debug.LogWarning("Info popup sprites: " + note));
            Debug.Log("Info popup sprites: " + written.Count + " written to " + string.Join(", ", InfoSpriteConverter.Folders));
        }
    }
}
