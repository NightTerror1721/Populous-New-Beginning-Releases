using System.Collections.Generic;
using Populous.Conversion;
using Populous.Conversion.Sprites;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Spell UI sprites</c> (T1): the pictures of <see cref="SpellSpriteConverter"/> as
    /// point-filtered sprite textures (1 pixel per unit), which load both as <c>Sprite</c> and as <c>Texture2D</c>.
    /// </summary>
    internal static class SpellUiSpriteImporter
    {
        [MenuItem("Populous/Import/Spell UI sprites")]
        public static void Import()
        {
            var notes = new List<string>();
            IReadOnlyList<ConvertedImage> images = SpellSpriteConverter.Convert(new OriginalFolder(OriginalInstallSettings.Path), notes);
            IReadOnlyList<string> written = ConvertedImageWriter.Write(images, SpellSpriteConverter.Folders);
            ConvertedImageWriter.Configure(written, (_, importer) =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 1;
                importer.filterMode = FilterMode.Point;
            });

            notes.ForEach(note => Debug.LogWarning("Spell UI sprites: " + note));
            Debug.Log("Spell UI sprites: " + written.Count + " written to " + string.Join(" and ", SpellSpriteConverter.Folders));
        }
    }
}
