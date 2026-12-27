using System.Collections.Generic;
using Populous.Conversion;
using Populous.Conversion.FrontEnd;
using Populous.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Ui
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Front-end art</c> (plan F13.10, D19): the pictures of <see cref="FrontEndArtConverter"/>
    /// as textures under <c>Resources/Ui/FrontEnd</c> (loaded at run time). The menu pieces go into the HUD atlas
    /// (<see cref="HudSpriteImporter"/>).
    /// </summary>
    internal static class FrontEndArtImporter
    {
        [MenuItem("Populous/Import/Front-end art")]
        public static void Import()
        {
            var notes = new List<string>();
            IReadOnlyList<ConvertedImage> images = FrontEndArtConverter.Convert(new OriginalFolder(OriginalInstallSettings.Path), notes);
            IReadOnlyList<string> written = ConvertedImageWriter.Write(images, new string[0]);
            ConvertedImageWriter.Configure(written, (_, importer) =>
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Bilinear;
            });

            notes.ForEach(note => Debug.LogWarning("Front-end art: " + note));
            Debug.Log("Front-end art: " + written.Count + " pictures written to " + FrontEndArtConverter.Folder);
        }
    }
}
