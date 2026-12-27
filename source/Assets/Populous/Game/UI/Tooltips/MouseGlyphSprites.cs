using Populous.UI.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace Populous.UI.Tooltips
{
    /// <summary>
    /// The little mice of the original's texts (<see cref="MouseGlyphs"/>: <c>{}</c> left, <c>|}</c> right) as a TMP sprite
    /// asset made at run time: a 9 × 12 body with the pressed button lit, as the F9.16 tooltip drew them.
    /// </summary>
    public static class MouseGlyphSprites
    {
        private const int W = 9;
        private const int H = 12;
        private static TMP_SpriteAsset s_asset;

        /// <summary>The glyphs' body colour (the tooltip's ink).</summary>
        public static readonly Color32 DefaultInk = new Color32(0x8f, 0x63, 0x1a, 0xff);

        /// <summary>The pressed button's colour.</summary>
        public static readonly Color32 DefaultButton = new Color32(0x4f, 0x2b, 0x0b, 0xff);

        /// <summary>The asset (made once), or null when TMP's sprite shader is missing.</summary>
        public static TMP_SpriteAsset Get(Color32 ink, Color32 button)
        {
            if (s_asset != null)
            {
                return s_asset;
            }

            Shader shader = Shader.Find("TextMeshPro/Sprite");
            if (shader == null)
            {
                return null;
            }

            var texture = new Texture2D(2 * (W + 1), H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "Mouse glyphs",
            };
            var pixels = new Color32[texture.width * texture.height];
            for (int g = 0; g < 2; g++)
            {
                int ox = g * (W + 1);
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        // Rows from the top: the button (x 1–3 left, 5–7 right, rows 1–4) and the split (x 4, rows 0–4) in the dark.
                        int row = y;
                        bool lit = row >= 1 && row <= 4 && x >= (g == 0 ? 1 : 5) && x <= (g == 0 ? 3 : 7);
                        bool split = x == 4 && row <= 4;
                        pixels[((H - 1 - y) * texture.width) + ox + x] = lit || split ? button : ink;
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = "Mouse glyphs";
            asset.hideFlags = HideFlags.DontSave;
            // A sprite asset made in code has no version: TMP would "upgrade" it from the legacy list (null) and throw.
            System.Reflection.MethodInfo setVersion = typeof(TMP_Asset).GetProperty("version")?.GetSetMethod(true);
            setVersion?.Invoke(asset, new object[] { "1.1.0" });
            asset.spriteSheet = texture;
            asset.material = new Material(shader) { hideFlags = HideFlags.DontSave, mainTexture = texture };
            asset.material.SetTexture(ShaderUtilities.ID_MainTex, texture);
            for (uint g = 0; g < 2; g++)
            {
                var glyph = new TMP_SpriteGlyph(g, new GlyphMetrics(W, H, 0, H - 2, W + 2), new GlyphRect((int)g * (W + 1), 0, W, H), 1f, 0);
                asset.spriteGlyphTable.Add(glyph);
                asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = g == 0 ? MouseGlyphs.Left : MouseGlyphs.Right, scale = 1f });
            }

            asset.UpdateLookupTables();
            s_asset = asset;
            return asset;
        }
    }
}
