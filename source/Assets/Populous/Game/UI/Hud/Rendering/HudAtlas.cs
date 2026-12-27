using System;
using System.Collections.Generic;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// One texture with every HUD sprite of a theme (plan F13 D20 (2)): packed once when the theme is taken, so all slot icons,
    /// pips, frames and badges of a canvas share one texture and batch together, whatever the project's sprite packer does.
    /// Quads ask for <see cref="Uv"/> by name; uGUI images ask for <see cref="SpriteOf"/> (made once per name). Point or
    /// bilinear filter from the theme.
    /// </summary>
    public sealed class HudAtlas : IDisposable
    {
        /// <summary>Texels between packed sprites (keeps bilinear filtering from bleeding).</summary>
        public const int Padding = 2;

        /// <summary>Largest atlas side.</summary>
        public const int MaxSize = 4096;

        private readonly Dictionary<string, Rect> _uv = new Dictionary<string, Rect>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Vector2Int> _sizes = new Dictionary<string, Vector2Int>(StringComparer.Ordinal);

        private HudAtlas(Texture2D texture, int scale)
        {
            Texture = texture;
            Scale = scale;
        }

        /// <summary>The packed texture (null when the set had no readable sprite).</summary>
        public Texture2D Texture { get; }

        /// <summary>Texels per virtual pixel.</summary>
        public int Scale { get; }

        /// <summary>Sprites packed.</summary>
        public int Count => _uv.Count;

        /// <summary>Packs the readable sprites of <paramref name="set"/> (may be null: an empty atlas).</summary>
        public static HudAtlas Build(HudSpriteSet set, FilterMode filter)
        {
            var names = new List<string>();
            var textures = new List<Texture2D>();
            if (set != null)
            {
                foreach (Sprite sprite in set.Sprites)
                {
                    Texture2D copy = Copy(sprite);
                    if (copy != null)
                    {
                        names.Add(sprite.name);
                        textures.Add(copy);
                        AddBoxSlots(sprite, names, textures);
                    }
                }
            }

            if (textures.Count == 0)
            {
                return new HudAtlas(null, set != null ? set.Scale : 1);
            }

            // One white block for bars and fills (HudPieces.White): sampled at its centre, so filtering never reaches the padding.
            var white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var opaque = new Color32[16];
            for (int i = 0; i < opaque.Length; i++)
            {
                opaque[i] = new Color32(255, 255, 255, 255);
            }

            white.SetPixels32(opaque);
            white.Apply(false, false);
            names.Add(HudPieces.White);
            textures.Add(white);

            var atlas = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                name = "HUD atlas " + (set != null ? set.name : string.Empty),
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            Rect[] rects = atlas.PackTextures(textures.ToArray(), Padding, MaxSize, false);
            if (rects == null || rects.Length != names.Count)
            {
                UnityEngine.Debug.LogError("HUD atlas: the theme's sprites do not fit in " + MaxSize + " px");
                for (int i = 0; i < textures.Count; i++)
                {
                    DestroyNow(textures[i]);
                }

                DestroyNow(atlas);
                return new HudAtlas(null, set.Scale);
            }

            var result = new HudAtlas(atlas, set.Scale);
            for (int i = 0; i < names.Count; i++)
            {
                result._uv[names[i]] = rects[i];
                result._sizes[names[i]] = new Vector2Int(textures[i].width, textures[i].height);
                DestroyNow(textures[i]);
            }

            Color32[] texels = atlas.GetPixels32();
            for (int i = 0; i < rects.Length; i++)
            {
                Extrude(texels, atlas.width, atlas.height, rects[i]);
            }

            atlas.SetPixels32(texels);
            atlas.Apply(false, false);
            return result;
        }

        /// <summary>
        /// Paints every tribe's colour box (<see cref="HudPieces.TribeBox"/>, plan F19.4.5) for <paramref name="palette"/>: a
        /// classic colour shows its own box (<c>tribe-frame-&lt;0–3&gt;</c>), any other the red box with red's ramp swapped for
        /// the colour's, shade by shade (the gold border stays); null (or a tribe without a colour) shows the classic box of
        /// its slot. Call when a match starts and after each theme change.
        /// </summary>
        public void PaintTribeBoxes(Populous.Data.Appearance.TribePalette palette)
        {
            if (Texture == null)
            {
                return;
            }

            Color32[] texels = Texture.GetPixels32();
            int w = Texture.width, h = Texture.height;
            Populous.Data.Appearance.TribeColourDefinition red = palette?.Classic(RedBox);
            for (int raw = 1; raw <= Populous.Core.Identity.TribeId.MaxTribes; raw++)
            {
                var tribe = Populous.Core.Identity.TribeId.FromRaw(raw);
                int classic = palette != null ? palette.ClassicIndex(tribe) : -1;
                Populous.Data.Appearance.TribeColourDefinition colour = palette?.ColourOf(tribe);
                bool recolour = classic < 0 && colour != null && red != null;
                int source = classic >= 0 ? classic : recolour ? RedBox : (raw - 1) & 3;
                foreach (string suffix in BoxSuffixes)
                {
                    string to = HudPieces.TribeBox(raw) + suffix;
                    string from = HudPieces.TribeFramePrefix + source.ToString(System.Globalization.CultureInfo.InvariantCulture) + suffix;
                    if (_uv.TryGetValue(to, out Rect target) && _uv.TryGetValue(from, out Rect origin))
                    {
                        CopyBox(texels, w, h, origin, target, recolour ? red : null, colour);
                        Extrude(texels, w, h, target);
                    }
                }
            }

            Texture.SetPixels32(texels);
            Texture.Apply(false, false);
        }

        /// <summary>True when the atlas has <paramref name="name"/>.</summary>
        public bool Has(string name) => name != null && _uv.ContainsKey(name);

        /// <summary>Texture coordinates of <paramref name="name"/> as (x0, y0, x1, y1); a 1-texel white-free zero rect when missing.</summary>
        public Vector4 Uv(string name)
        {
            if (name != null && _uv.TryGetValue(name, out Rect r))
            {
                return new Vector4(r.xMin, r.yMin, r.xMax, r.yMax);
            }

            return Vector4.zero;
        }

        /// <summary>Size of <paramref name="name"/> in virtual pixels (texels / scale); zero when missing.</summary>
        public Vector2 SizeOf(string name) =>
            name != null && _sizes.TryGetValue(name, out Vector2Int s) ? new Vector2(s.x / (float)Scale, s.y / (float)Scale) : Vector2.zero;

        /// <summary>A uGUI sprite of <paramref name="name"/> cut from the atlas (made on first use), or null.</summary>
        public Sprite SpriteOf(string name)
        {
            if (Texture == null || name == null)
            {
                return null;
            }

            if (_sprites.TryGetValue(name, out Sprite sprite))
            {
                return sprite;
            }

            if (!_uv.TryGetValue(name, out Rect r))
            {
                return null;
            }

            var pixels = new Rect(r.x * Texture.width, r.y * Texture.height, r.width * Texture.width, r.height * Texture.height);
            sprite = Sprite.Create(Texture, pixels, new Vector2(0.5f, 0.5f), Scale, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            _sprites[name] = sprite;
            return sprite;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (KeyValuePair<string, Sprite> pair in _sprites)
            {
                DestroyNow(pair.Value);
            }

            _sprites.Clear();
            DestroyNow(Texture);
        }

        /// <summary>
        /// Copies the edge texels of a packed sprite into its share of the padding (<see cref="Padding"/> / 2 per side, corners
        /// too), so a quad sampling the sprite's edge (bilinear filter, fractional scale, nine-slice tiles) reads the sprite's
        /// own colour and not the empty padding: no seam lines between the tiles of a frame.
        /// </summary>
        internal static void Extrude(Color32[] texels, int width, int height, Rect uv)
        {
            int x0 = Mathf.RoundToInt(uv.xMin * width), x1 = Mathf.RoundToInt(uv.xMax * width) - 1;
            int y0 = Mathf.RoundToInt(uv.yMin * height), y1 = Mathf.RoundToInt(uv.yMax * height) - 1;
            if (x1 < x0 || y1 < y0)
            {
                return;
            }

            const int Border = Padding / 2;
            int ex0 = Math.Max(0, x0 - Border), ex1 = Math.Min(width - 1, x1 + Border);
            int ey0 = Math.Max(0, y0 - Border), ey1 = Math.Min(height - 1, y1 + Border);
            for (int y = ey0; y <= ey1; y++)
            {
                int sy = Mathf.Clamp(y, y0, y1);
                for (int x = ex0; x <= ex1; x++)
                {
                    if (x >= x0 && x <= x1 && y >= y0 && y <= y1)
                    {
                        x = x1; // inside the sprite: jump to its right edge
                        continue;
                    }

                    texels[(y * width) + x] = texels[(sy * width) + Mathf.Clamp(x, x0, x1)];
                }
            }
        }

        // The classic box recoloured for other colours: red's (its shades 3–7 sit evenly in the box).
        private const int RedBox = 1;

        // The pieces of a box: "-0" … "-8", the hover set "-hover-0" … "-hover-8" and the held one "-held-0" … "-held-8".
        private static readonly string[] BoxSuffixes = BuildBoxSuffixes();

        private static string[] BuildBoxSuffixes()
        {
            var all = new string[27];
            for (int i = 0; i < 9; i++)
            {
                string n = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                all[i] = "-" + n;
                all[9 + i] = "-hover-" + n;
                all[18 + i] = "-held-" + n;
            }

            return all;
        }

        // Blue's box pieces also reserve one slot per tribe (painted by PaintTribeBoxes; same size: the classic boxes match).
        private static void AddBoxSlots(Sprite sprite, List<string> names, List<Texture2D> textures)
        {
            string first = HudPieces.TribeFramePrefix + "0";
            if (!sprite.name.StartsWith(first, StringComparison.Ordinal))
            {
                return;
            }

            string suffix = sprite.name.Substring(first.Length);
            if (Array.IndexOf(BoxSuffixes, suffix) < 0)
            {
                return;
            }

            for (int raw = 1; raw <= Populous.Core.Identity.TribeId.MaxTribes; raw++)
            {
                Texture2D slot = Copy(sprite);
                names.Add(HudPieces.TribeBox(raw) + suffix);
                textures.Add(slot);
            }
        }

        // One box piece onto another of the same size; with from / to colours, every texel of a shade of from takes that shade of to.
        private static void CopyBox(Color32[] texels, int width, int height, Rect origin, Rect target,
            Populous.Data.Appearance.TribeColourDefinition from, Populous.Data.Appearance.TribeColourDefinition to)
        {
            int ox = Mathf.RoundToInt(origin.xMin * width), oy = Mathf.RoundToInt(origin.yMin * height);
            int tx = Mathf.RoundToInt(target.xMin * width), ty = Mathf.RoundToInt(target.yMin * height);
            int bw = Mathf.RoundToInt(target.width * width), bh = Mathf.RoundToInt(target.height * height);
            if (bw != Mathf.RoundToInt(origin.width * width) || bh != Mathf.RoundToInt(origin.height * height))
            {
                return;
            }

            for (int y = 0; y < bh; y++)
            {
                for (int x = 0; x < bw; x++)
                {
                    Color32 c = texels[((oy + y) * width) + ox + x];
                    if (from != null && to != null && c.a > 0)
                    {
                        uint rgb = ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;
                        for (int k = 0; k < Populous.Data.Appearance.TribeColourDefinition.Shades; k++)
                        {
                            if (from.Shade(k) == rgb)
                            {
                                uint n = to.Shade(k);
                                c = new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, c.a);
                                break;
                            }
                        }
                    }

                    texels[((ty + y) * width) + tx + x] = c;
                }
            }
        }

        private static Texture2D Copy(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
            {
                return null;
            }

            Rect r = sprite.rect; // the whole picture: textureRect is cut to the mesh, which depends on how the sprite was made
            int x = Mathf.RoundToInt(r.x), y = Mathf.RoundToInt(r.y), w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (w <= 0 || h <= 0)
            {
                return null;
            }

            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            copy.SetPixels(sprite.texture.GetPixels(x, y, w, h));
            copy.Apply(false, false);
            return copy;
        }

        private static void DestroyNow(UnityEngine.Object o)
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
