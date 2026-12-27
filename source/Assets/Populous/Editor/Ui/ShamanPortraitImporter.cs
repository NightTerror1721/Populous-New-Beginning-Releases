using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Sprites;
using Populous.Data.Looks;
using Populous.Editor.Graphics;
using Populous.Editor.Import;
using Populous.UI.Theme;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Ui
{
    /// <summary>
    /// The skirmish shaman picker's portraits (plan F19.5.6, <see cref="ShamanPortraits"/>) from the people sheets of the
    /// project. They join both HUD sprite sets; the HUD import keeps them.
    /// </summary>
    internal static class ShamanPortraitImporter
    {
        [MenuItem("Populous/Import/Shaman portraits")]
        public static void Import()
        {
            foreach (string look in new[] { HudSpriteConverter.Classic, HudSpriteConverter.Modern })
            {
                string setPath = HudSpriteImporter.SetPath(look);
                HudSpriteSet set = AssetDatabase.LoadAssetAtPath<HudSpriteSet>(setPath);
                if (set == null)
                {
                    Debug.LogError("Shaman portraits: no " + setPath + " (run Populous > Import > HUD sprites).");
                    continue;
                }

                List<Sprite> sprites = HudSpriteImporter.WriteSprites(Convert(look), look);
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (Sprite s in sprites)
                {
                    names.Add(s.name);
                }

                var all = new List<Sprite>();
                foreach (Sprite s in set.Sprites)
                {
                    if (s != null && !names.Contains(s.name))
                    {
                        all.Add(s);
                    }
                }

                all.AddRange(sprites);
                set.Set(all.ToArray(), set.Scale);
                EditorUtility.SetDirty(set);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Shaman portraits: " + TribeLook.ShamanDesigns + " designs written.");
        }

        /// <summary>The portraits of every design whose sheet is in the project, for <paramref name="look"/>.</summary>
        public static List<ConvertedImage> Convert(string look)
        {
            var images = new List<ConvertedImage>();
            for (int design = 1; design <= TribeLook.ShamanDesigns; design++)
            {
                string sheet = ConvertedImageWriter.AssetsRoot + ShamanPortraits.SheetOf(design);
                string mask = ConvertedImageWriter.AssetsRoot + ShamanPortraits.MaskOf(design);
                if (!File.Exists(sheet) || !File.Exists(mask))
                {
                    Debug.LogWarning("Shaman portraits: no " + sheet + " or its mask.");
                    continue;
                }

                images.AddRange(ShamanPortraits.Of(design, PngEncoder.Decode(File.ReadAllBytes(sheet)), PngEncoder.Decode(File.ReadAllBytes(mask)), look));
            }

            return images;
        }
    }
}
