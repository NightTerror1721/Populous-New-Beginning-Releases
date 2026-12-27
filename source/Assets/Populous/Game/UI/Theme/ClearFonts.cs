using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>
    /// The menus' fonts of the option <i>Clear font</i>: one modern font (Inter) in place of every original one, in flat light
    /// colours. What it does not have (Japanese) is drawn with the original's glyphs. Made on first use, from
    /// <c>Resources/Ui/ClearFont</c>.
    /// </summary>
    public sealed class ClearFonts : IGameFonts, IDisposable
    {
        private const string FontPath = "Ui/ClearFont/Inter-Medium";
        private const string MaterialPath = "Ui/Fonts/Variants/TmpSdf-Underlay"; // its shader variant is kept in builds

        private const int PointSize = 64;
        private const int Padding = 7;
        private const int AtlasSize = 1024;

        // Its small letters come out as high as the original's, and its lines no taller.
        private const float Scale = 0.92f;

        private static readonly Dictionary<string, Color32> Colours = new Dictionary<string, Color32>(StringComparer.Ordinal)
        {
            ["FrontEnd-ft"] = new Color32(0xB9, 0xA8, 0x7C, 0xFF), // greyed
            ["FrontEnd-lo"] = new Color32(0xFF, 0xE6, 0xA0, 0xFF),
            ["FrontEnd-hi"] = new Color32(0xFF, 0xFF, 0xFF, 0xFF),
            ["FrontEnd-ti"] = new Color32(0xFF, 0xC9, 0x52, 0xFF),
        };

        private readonly IGameFonts _original;
        private readonly Dictionary<string, Material> _roles = new Dictionary<string, Material>(StringComparer.Ordinal);
        private TMP_FontAsset _font;

        /// <summary>The clear font over <paramref name="original"/>, which has the characters it lacks.</summary>
        public ClearFonts(IGameFonts original) => _original = original ?? throw new ArgumentNullException(nameof(original));

        /// <inheritdoc/>
        public TMP_FontAsset Font(string name)
        {
            if (_font == null)
            {
                _font = Make();
            }

            return _font != null ? _font : _original.Font(name);
        }

        /// <inheritdoc/>
        public Material Role(string name)
        {
            TMP_FontAsset font = Font(name);
            if (_font == null || !Colours.TryGetValue(name, out Color32 colour))
            {
                return _original.Role(name);
            }

            if (!_roles.TryGetValue(name, out Material role) || role == null)
            {
                role = new Material(font.material) { name = name + " (clear)", hideFlags = HideFlags.DontSave };
                role.SetColor(ShaderUtilities.ID_FaceColor, colour);
                _roles[name] = role;
            }

            return role;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (Material role in _roles.Values)
            {
                Drop(role);
            }

            _roles.Clear();
            if (_font != null)
            {
                foreach (Texture2D atlas in _font.atlasTextures)
                {
                    Drop(atlas);
                }

                Drop(_font.material);
                Drop(_font);
                _font = null;
            }
        }

        private TMP_FontAsset Make()
        {
            var source = Resources.Load<Font>(FontPath);
            var variant = Resources.Load<Material>(MaterialPath);
            if (source == null || variant == null)
            {
                return null;
            }

            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, PointSize, Padding, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                AtlasSize, AtlasSize);
            if (font == null)
            {
                return null;
            }

            // Its own material is the mobile shader's, which has neither the ink's ramp nor the soft shadow the menus use.
            Material made = font.material;
            var material = new Material(variant) { name = "Clear font", hideFlags = HideFlags.DontSave };
            material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, AtlasSize);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, AtlasSize);
            material.SetFloat(ShaderUtilities.ID_GradientScale, Padding + 1);
            material.SetFloat(ShaderUtilities.ID_WeightNormal, font.normalStyle);
            material.SetFloat(ShaderUtilities.ID_WeightBold, font.boldStyle);
            font.material = material;
            Drop(made);

            UnityEngine.TextCore.FaceInfo face = font.faceInfo;
            face.scale = Scale;
            face.lineHeight = face.pointSize / Scale;
            font.faceInfo = face;
            font.name = "Clear font";
            font.hideFlags = HideFlags.DontSave;
            TMP_FontAsset fallback = _original.Font("FrontEnd-we");
            if (fallback != null)
            {
                font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            }

            return font;
        }

        private static void Drop(UnityEngine.Object made)
        {
            if (made == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(made);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(made);
            }
        }
    }
}
