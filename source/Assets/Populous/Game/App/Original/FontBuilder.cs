using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Conversion.FrontEnd;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Populous.App.Original
{
    /// <summary>
    /// Makes TextMesh Pro fonts and text role materials of the converted sheets and colour ramps (plan F13.2, D18), for the
    /// editor's import and for the game (plan F18.5.3).
    /// </summary>
    public static class FontBuilder
    {
        private const string ShaderName = "TextMeshPro/Distance Field";

        // The dark outline of the glyphs, in atlas texels (about one pixel of the original 33 px font at menu size).
        private const float OutlineTexels = 1.08f;

        /// <summary>The atlas of <paramref name="sheet"/>.</summary>
        public static Texture2D Atlas(GlyphSheet sheet)
        {
            var atlas = new Texture2D(GlyphSheet.Width, sheet.Height, TextureFormat.Alpha8, false) { name = sheet.Name + " Atlas" };
            atlas.LoadRawTextureData(sheet.Pixels);
            atlas.Apply(false, true);
            return atlas;
        }

        /// <summary>The plain material of a font whose atlas is <paramref name="atlas"/>.</summary>
        public static Material PlainMaterial(GlyphSheet sheet, Texture2D atlas)
        {
            ShaderUtilities.GetShaderPropertyIDs();
            var material = new Material(Shader.Find(ShaderName)) { name = sheet.Name + " Material" };
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, atlas.width);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, atlas.height);
            material.SetFloat(ShaderUtilities.ID_GradientScale, GlyphSheet.Padding + 1);
            material.SetFloat(ShaderUtilities.ID_WeightNormal, 0f);
            material.SetFloat(ShaderUtilities.ID_WeightBold, 0.75f);
            return material;
        }

        /// <summary>Fills <paramref name="font"/> with the glyphs and metrics of <paramref name="sheet"/>.</summary>
        public static void Fill(TMP_FontAsset font, GlyphSheet sheet, Texture2D atlas, Material material)
        {
            GlyphSet set = sheet.Set;
            var glyphs = new List<Glyph>(set.Glyphs.Count);
            var characters = new List<TMP_Character>(set.Glyphs.Count);
            for (int i = 0; i < set.Glyphs.Count; i++)
            {
                GlyphBitmap g = set.Glyphs[i];
                var rect = new GlyphRect(sheet.Places[i].X, sheet.Places[i].Y, g.Width, g.Height);
                var glyph = new Glyph((uint)i, new GlyphMetrics(g.Width, g.Height, g.BearingX, g.BearingY, g.Advance), rect, 1f, 0);
                glyphs.Add(glyph);
                characters.Add(new TMP_Character(g.Unicode, glyph));
            }

            // TextMesh Pro sets these only in its editor. Without the version, ReadFontAssetDefinition "upgrades" (wipes) the tables.
            JsonUtility.FromJsonOverwrite(string.Format(CultureInfo.InvariantCulture,
                "{{\"m_Version\":\"1.1.0\",\"m_AtlasWidth\":{0},\"m_AtlasHeight\":{1},\"m_AtlasPadding\":{2},\"m_AtlasRenderMode\":{3}}}",
                GlyphSheet.Width, sheet.Height, GlyphSheet.Padding, (int)GlyphRenderMode.SDFAA), font);
            font.name = sheet.Name;
            font.faceInfo = FaceOf(sheet);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.glyphTable.Clear();
            font.glyphTable.AddRange(glyphs);
            font.characterTable.Clear();
            font.characterTable.AddRange(characters);
            font.atlasTextures = new[] { atlas };
            font.material = material;
            font.ReadFontAssetDefinition();
        }

        /// <summary>The colours of <paramref name="role"/> as a texture (top = capital tops).</summary>
        public static Texture2D Ramp(ColourRamp role)
        {
            var face = new Texture2D(1, role.Face.Height, TextureFormat.RGBA32, false)
            {
                name = role.Name + " Ramp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            face.LoadRawTextureData(role.Face.Rgba);
            face.Apply(false);
            return face;
        }

        /// <summary>
        /// Gives <paramref name="material"/>, a copy of the font's, the look of <paramref name="role"/>: its colours, a bevel lit
        /// from the top left as the original glyphs are, and an outline in the ramp's dark colour.
        /// </summary>
        public static void Paint(Material material, ColourRamp role, Texture2D ramp)
        {
            material.SetTexture(ShaderUtilities.ID_FaceTex, ramp);
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(role.Outline.R, role.Outline.G, role.Outline.B, 255));
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineTexels / (GlyphSheet.Padding + 1)); // SDF units scale with the padding
            material.EnableKeyword("BEVEL_ON");
            material.SetFloat("_Bevel", 0.4f);
            material.SetFloat("_BevelOffset", 0f);
            material.SetFloat("_BevelWidth", 0f);
            material.SetFloat("_BevelClamp", 0f);
            material.SetFloat("_BevelRoundness", 0.5f);
            material.SetFloat(ShaderUtilities.ID_LightAngle, 2.36f);
        }

        private static FaceInfo FaceOf(GlyphSheet sheet)
        {
            GlyphSet set = sheet.Set;
            return new FaceInfo
            {
                familyName = sheet.Name,
                styleName = "Regular",
                pointSize = set.LineHeight,
                scale = 1f,
                lineHeight = set.LineHeight,
                ascentLine = set.Ascent,
                capLine = set.CapLine,
                meanLine = set.CapLine,
                baseline = 0,
                descentLine = set.Ascent - set.LineHeight,
                underlineOffset = -set.LineHeight / 12f,
                underlineThickness = Math.Max(1, set.LineHeight / 18),
                strikethroughOffset = set.CapLine / 2f,
                strikethroughThickness = Math.Max(1, set.LineHeight / 18),
                superscriptOffset = set.CapLine,
                superscriptSize = 0.5f,
                subscriptOffset = -set.LineHeight / 6f,
                subscriptSize = 0.5f,
                tabWidth = set.LineHeight / 2f,
            };
        }
    }
}
