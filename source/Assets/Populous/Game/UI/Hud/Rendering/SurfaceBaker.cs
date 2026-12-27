using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// Bakes surfaces made of many small pieces into one texture each, once (plan F13 D20 (1)): the panel background, page
    /// frames, the message box slab, menu boxes. Keyed by <see cref="SurfaceKey"/> (recipe, size, pieces' version, scale): the
    /// same key hands back the same texture; a new size or a theme change bakes a new one. At most <see cref="Capacity"/>
    /// textures are kept; the least recently used one is destroyed past that. The composition runs on the CPU
    /// (<see cref="SurfaceCompositor"/>) into a buffer reused while the size stays: no GPU state, exact pixels; it allocates only when it bakes.
    /// </summary>
    public sealed class SurfaceBaker : IDisposable
    {
        /// <summary>Textures kept by default.</summary>
        public const int DefaultCapacity = 16;

        private readonly IPieceSource _pieces;
        private readonly Dictionary<SurfaceKey, Entry> _cache = new Dictionary<SurfaceKey, Entry>();
        private readonly List<SurfaceKey> _evict = new List<SurfaceKey>();
        private Color32[] _buffer = Array.Empty<Color32>();
        private long _clock;

        /// <summary>A baker over <paramref name="pieces"/>, keeping up to <paramref name="capacity"/> textures.</summary>
        public SurfaceBaker(IPieceSource pieces, int capacity = DefaultCapacity)
        {
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            Capacity = Math.Max(1, capacity);
        }

        /// <summary>Most textures kept.</summary>
        public int Capacity { get; }

        /// <summary>Textures held now.</summary>
        public int Count => _cache.Count;

        /// <summary>Compositions made so far (a cache hit makes none).</summary>
        public int BakeCount { get; private set; }

        /// <summary>Filter of new textures (the theme's: point for Classic, bilinear for Modern).</summary>
        public FilterMode Filter { get; set; } = FilterMode.Point;

        /// <summary>The texture of <paramref name="recipe"/> as its pieces look now; baked when its key is new.</summary>
        public Texture2D Bake(SurfaceRecipe recipe)
        {
            if (recipe == null)
            {
                throw new ArgumentNullException(nameof(recipe));
            }

            int scale = Math.Max(1, _pieces.Scale);
            var key = new SurfaceKey(recipe.Id, recipe.Width, recipe.Height, _pieces.Version, scale);
            _clock++;
            if (_cache.TryGetValue(key, out Entry hit) && hit.Texture != null)
            {
                hit.LastUse = _clock;
                return hit.Texture;
            }

            DropStale(recipe.Id, key);
            int width = recipe.Width * scale;
            int height = recipe.Height * scale;
            if (_buffer.Length != width * height)
            {
                _buffer = new Color32[width * height];
            }

            SurfaceCompositor.Compose(recipe, _pieces, _buffer);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "HUD surface " + recipe.Id + " " + recipe.Width + "x" + recipe.Height,
                filterMode = Filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(_buffer);
            texture.Apply(false, true);
            BakeCount++;
            _cache[key] = new Entry { Texture = texture, LastUse = _clock };
            Trim();
            return texture;
        }

        /// <summary>Destroys every texture (theme or scale change, or shut-down).</summary>
        public void Clear()
        {
            foreach (KeyValuePair<SurfaceKey, Entry> pair in _cache)
            {
                Destroy(pair.Value.Texture);
            }

            _cache.Clear();
        }

        /// <inheritdoc/>
        public void Dispose() => Clear();

        // Older versions of the same recipe (another theme) are never asked for again.
        private void DropStale(string id, SurfaceKey fresh)
        {
            _evict.Clear();
            foreach (KeyValuePair<SurfaceKey, Entry> pair in _cache)
            {
                if (string.Equals(pair.Key.Id, id, StringComparison.Ordinal)
                    && (pair.Key.PiecesVersion != fresh.PiecesVersion || pair.Key.Scale != fresh.Scale))
                {
                    _evict.Add(pair.Key);
                }
            }

            for (int i = 0; i < _evict.Count; i++)
            {
                Destroy(_cache[_evict[i]].Texture);
                _cache.Remove(_evict[i]);
            }
        }

        private void Trim()
        {
            while (_cache.Count > Capacity)
            {
                SurfaceKey oldest = default;
                long best = long.MaxValue;
                foreach (KeyValuePair<SurfaceKey, Entry> pair in _cache)
                {
                    if (pair.Value.LastUse < best)
                    {
                        best = pair.Value.LastUse;
                        oldest = pair.Key;
                    }
                }

                Destroy(_cache[oldest].Texture);
                _cache.Remove(oldest);
            }
        }

        private static void Destroy(UnityEngine.Object texture)
        {
            if (texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private sealed class Entry
        {
            public Texture2D Texture;
            public long LastUse;
        }
    }
}
