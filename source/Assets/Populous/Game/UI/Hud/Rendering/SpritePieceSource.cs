using System.Collections.Generic;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// <see cref="IPieceSource"/> over a theme's <see cref="HudSpriteSet"/>: reads each sprite's pixels once (its texture must
    /// be readable; the importer marks it) and keeps them until the set changes (<see cref="Use"/> moves the version, so every
    /// baked surface is baked again in the new look).
    /// </summary>
    public sealed class SpritePieceSource : IPieceSource
    {
        private readonly Dictionary<string, PiecePixels> _cache = new Dictionary<string, PiecePixels>(System.StringComparer.Ordinal);
        private HudSpriteSet _set;

        /// <summary>A source over <paramref name="set"/> (may be null: no piece).</summary>
        public SpritePieceSource(HudSpriteSet set) => Use(set);

        /// <inheritdoc/>
        public int Scale => _set != null ? _set.Scale : 1;

        /// <inheritdoc/>
        public int Version { get; private set; }

        /// <summary>Switches to <paramref name="set"/> (theme change).</summary>
        public void Use(HudSpriteSet set)
        {
            _set = set;
            _cache.Clear();
            Version++;
        }

        /// <inheritdoc/>
        public bool TryGet(string name, out PiecePixels piece)
        {
            if (_cache.TryGetValue(name, out piece))
            {
                return piece != null;
            }

            piece = Read(_set != null ? _set.Get(name) : null);
            _cache[name] = piece;
            return piece != null;
        }

        private static PiecePixels Read(Sprite sprite)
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

            Color[] bottomUp = sprite.texture.GetPixels(x, y, w, h);
            var topDown = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int src = (h - 1 - row) * w;
                int dst = row * w;
                for (int col = 0; col < w; col++)
                {
                    topDown[dst + col] = bottomUp[src + col];
                }
            }

            return new PiecePixels(w, h, topDown);
        }
    }
}
