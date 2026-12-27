using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// The HUD atlas as a TMP sprite asset (plan F13.11.6): <c>&lt;sprite name="icon-blast-available"&gt;</c> in a rich text draws
    /// that atlas sprite inline. Sprites are added on first use (<see cref="Ensure"/>), sized by TMP to the line's ascender; the
    /// mouse glyphs (<see cref="Populous.UI.Tooltips.MouseGlyphSprites"/>) are its fallback, so one asset serves every label.
    /// Remade when the atlas changes (a theme switch).
    /// </summary>
    public sealed class HudIconSprites : IDisposable
    {
        private readonly HashSet<string> _added = new HashSet<string>(StringComparer.Ordinal);
        private HudAtlas _atlas;
        private TMP_SpriteAsset _asset;
        private uint _nextGlyph;

        /// <summary>The asset (null until an atlas with a texture is used, or when TMP's sprite shader is missing).</summary>
        public TMP_SpriteAsset Asset => _asset;

        /// <summary>The fallback asset (the mouse glyphs by default), added to each new asset.</summary>
        public TMP_SpriteAsset Fallback { get; set; } = Populous.UI.Tooltips.MouseGlyphSprites.Get(
            Populous.UI.Tooltips.MouseGlyphSprites.DefaultInk, Populous.UI.Tooltips.MouseGlyphSprites.DefaultButton);

        /// <summary>
        /// Uses <paramref name="atlas"/>. A new atlas (a theme switch) refills the same asset in place, with the sprites added so
        /// far, so labels that hold it keep their icons.
        /// </summary>
        public void Use(HudAtlas atlas)
        {
            if (ReferenceEquals(atlas, _atlas) && _asset != null)
            {
                return;
            }

            _atlas = atlas;
            if (atlas == null || atlas.Texture == null)
            {
                return; // the asset (if any) keeps its old sprites until an atlas comes
            }

            if (_asset == null)
            {
                Shader shader = Shader.Find("TextMeshPro/Sprite");
                if (shader == null)
                {
                    return;
                }

                TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                asset.name = "HUD icons";
                asset.hideFlags = HideFlags.DontSave;
                // As MouseGlyphSprites: a code-made asset needs a version, or TMP "upgrades" it from the legacy list and throws.
                System.Reflection.MethodInfo setVersion = typeof(TMP_Asset).GetProperty("version")?.GetSetMethod(true);
                setVersion?.Invoke(asset, new object[] { "1.1.0" });
                asset.material = new Material(shader) { hideFlags = HideFlags.DontSave };
                if (Fallback != null)
                {
                    asset.fallbackSpriteAssets = new List<TMP_SpriteAsset> { Fallback };
                }

                _asset = asset;
            }

            _asset.spriteSheet = atlas.Texture;
            _asset.material.mainTexture = atlas.Texture;
            _asset.material.SetTexture(ShaderUtilities.ID_MainTex, atlas.Texture);
            _asset.spriteGlyphTable.Clear();
            _asset.spriteCharacterTable.Clear();
            _nextGlyph = 0;
            var again = new List<string>(_added);
            _added.Clear();
            foreach (string name in again)
            {
                Add(name);
            }

            _asset.UpdateLookupTables();
        }

        /// <summary>
        /// Makes atlas sprite <paramref name="name"/> usable as <c>&lt;sprite name="…"&gt;</c>; false when the atlas has no such
        /// sprite (or there is no asset).
        /// </summary>
        public bool Ensure(string name)
        {
            if (_asset == null || _atlas == null || string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (_added.Contains(name))
            {
                return true;
            }

            if (!_atlas.Has(name))
            {
                return false;
            }

            Add(name);
            _asset.UpdateLookupTables();
            return _added.Contains(name);
        }

        // Adds atlas sprite `name` to the tables (no lookup refresh).
        private void Add(string name)
        {
            if (!_atlas.Has(name))
            {
                return;
            }

            Vector4 uv = _atlas.Uv(name);
            Texture2D t = _atlas.Texture;
            int x = Mathf.RoundToInt(uv.x * t.width);
            int y = Mathf.RoundToInt(uv.y * t.height);
            int w = Mathf.Max(1, Mathf.RoundToInt((uv.z - uv.x) * t.width));
            int h = Mathf.Max(1, Mathf.RoundToInt((uv.w - uv.y) * t.height));
            uint index = _nextGlyph++;
            // Bearing ~ 85 % of the height above the baseline, a texel of space after it (as the mouse glyphs).
            var glyph = new TMP_SpriteGlyph(index, new GlyphMetrics(w, h, 0, Mathf.RoundToInt(h * 0.85f), w + Mathf.Max(1, w / 12)),
                new GlyphRect(x, y, w, h), 1f, 0);
            _asset.spriteGlyphTable.Add(glyph);
            _asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = name, scale = 1f });
            _added.Add(name);
        }

        /// <inheritdoc/>
        public void Dispose() => Drop();

        private void Drop()
        {
            if (_asset != null)
            {
                Kill(_asset.material);
                Kill(_asset);
            }

            _asset = null;
            _atlas = null;
            _added.Clear();
            _nextGlyph = 0;
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }
    }
}
