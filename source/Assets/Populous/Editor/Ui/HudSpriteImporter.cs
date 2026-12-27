using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Sprites;
using Populous.Editor.Import;
using Populous.UI.Theme;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Ui
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; HUD sprites</c> (plan F13.1, D8): the pictures of <see cref="HudSpriteConverter"/> and the
    /// shaman portraits as readable, point-filtered sprites, once a look. Each look's folder gets a <see cref="HudSpriteSet"/>;
    /// the themes <c>Resources/Ui/Themes/Classic</c> (integer scale, point) and <c>Modern</c> (fractional, bilinear, effects)
    /// are created when missing and pointed at their set. The HUD packs each set into one atlas at run time (D20 (2)).
    /// </summary>
    internal static class HudSpriteImporter
    {
        /// <summary>Folder of the themes (Resources path <c>Ui/Themes</c>).</summary>
        public const string ThemeFolder = "Assets/Populous/Resources/Ui/Themes";

        [MenuItem("Populous/Import/HUD sprites")]
        public static void Import()
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            HudSpriteSet classic = WriteSet(files, HudSpriteConverter.Classic);
            HudSpriteSet modern = WriteSet(files, HudSpriteConverter.Modern);
            Theme("Classic", "classic", HudScaleRule.Integer, FilterMode.Point, classic, false);
            Theme("Modern", "modern", HudScaleRule.Fractional, FilterMode.Bilinear, modern, true);
            AssetDatabase.SaveAssets();
            Debug.Log("HUD sprites: " + classic.Sprites.Count + " sprites per theme written to " + HudSpriteConverter.Folder);
        }

        /// <summary>Project path of a look's sprite set.</summary>
        public static string SetPath(string look) => ConvertedImageWriter.AssetsRoot + HudSpriteConverter.Folder + "/HudSprites-" + look + ".asset";

        /// <summary>Writes a look's <paramref name="images"/> as HUD sprites and loads them; <paramref name="ownedFolders"/> as <see cref="ConvertedImageWriter.Write"/>.</summary>
        public static List<Sprite> WriteSprites(IEnumerable<ConvertedImage> images, string look, params string[] ownedFolders)
        {
            IReadOnlyList<string> written = ConvertedImageWriter.Write(images, ownedFolders);
            ConvertedImageWriter.Configure(written, (_, importer) =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = HudSpriteConverter.ScaleOf(look);
                importer.filterMode = FilterMode.Point;
                importer.isReadable = true;
            });

            var sprites = new List<Sprite>(written.Count);
            foreach (string path in written)
            {
                Sprite loaded = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (loaded != null)
                {
                    sprites.Add(loaded);
                }
            }

            return sprites;
        }

        private static HudSpriteSet WriteSet(IOriginalFiles files, string look)
        {
            var notes = new List<string>();
            var images = new List<ConvertedImage>(HudSpriteConverter.Convert(files, look, notes));
            images.AddRange(ShamanPortraitImporter.Convert(look)); // F19.5.6: the skirmish picker's portraits
            notes.ForEach(note => Debug.LogWarning("HUD sprites: " + note));
            List<Sprite> sprites = WriteSprites(images, look, HudSpriteConverter.FolderOf(look));

            HudSpriteSet set = AssetDatabase.LoadAssetAtPath<HudSpriteSet>(SetPath(look));
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<HudSpriteSet>();
                AssetDatabase.CreateAsset(set, SetPath(look));
            }

            set.Set(sprites.ToArray(), HudSpriteConverter.ScaleOf(look));
            EditorUtility.SetDirty(set);
            return set;
        }

        private static void Theme(string file, string id, HudScaleRule rule, FilterMode filter, HudSpriteSet sprites, bool effects)
        {
            Directory.CreateDirectory(ThemeFolder);
            string path = ThemeFolder + "/" + file + ".asset";
            HudTheme theme = AssetDatabase.LoadAssetAtPath<HudTheme>(path);
            if (theme == null)
            {
                theme = HudTheme.Create(id, rule, filter, sprites, effects);
                AssetDatabase.CreateAsset(theme, path);
            }
            else
            {
                theme.SetSprites(sprites);
            }

            EditorUtility.SetDirty(theme);
        }
    }
}
