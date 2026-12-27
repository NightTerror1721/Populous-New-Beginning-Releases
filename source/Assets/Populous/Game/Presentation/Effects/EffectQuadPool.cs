using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The effect views' quads, their shared material, atlas and textures: quads are made once and handed back when a visual
    /// ends, so playing a cue reuses them (no allocation on the hot path). A quad is only data; <see cref="Draw"/> draws every
    /// shown one as one batch a frame (<see cref="EffectBatch"/>). The 1.5 blends every effect sprite alike (source alpha, one
    /// minus source alpha): the opaque, ghost and tinted looks differ only in the alpha baked into the frames.
    /// </summary>
    internal sealed class EffectQuadPool
    {
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private readonly Material _material;
        private readonly EffectAtlas _atlas = new EffectAtlas();
        private readonly EffectBatch _batch;
        private readonly Stack<EffectQuad> _free = new Stack<EffectQuad>();
        private readonly List<EffectQuad> _all = new List<EffectQuad>();
        private readonly List<EffectQuad> _owned = new List<EffectQuad>(); // taken or kept: the only ones the batch looks at
        private Texture2D _white;
        private Texture2D _glow;

        /// <summary>A pool drawing with <paramref name="shader"/>.</summary>
        public EffectQuadPool(Shader shader)
        {
            _material = new Material(shader) { name = "Effects", hideFlags = HideFlags.DontSave };
            _material.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _batch = new EffectBatch(_atlas, _material);
        }

        /// <summary>Quads made so far.</summary>
        public int Made => _all.Count;

        /// <summary>Quads drawn by the last <see cref="Draw"/>.</summary>
        public int LastDrawn => _batch.LastDrawn;

        /// <summary>Draw calls of the last <see cref="Draw"/>.</summary>
        public int LastDrawCalls => _batch.LastDrawCalls;

        /// <summary>A plain white texture (the flies' dots), made the first time it is asked for.</summary>
        public Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    // 2 × 2 so a dot's uv rectangle in the atlas is never a single edge texel.
                    _white = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Effects white", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point };
                    _white.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
                    _white.Apply(false, false);
                }

                return _white;
            }
        }

        /// <summary>
        /// The glow strip the bolts and sparks are drawn with, made the first time it is asked for: the bilinear 32-texel strip
        /// sampled finely, as the atlas is point-sampled.
        /// </summary>
        public Texture2D Glow => _glow != null ? _glow : _glow = EffectGlowTexture.CreateFineStrip(4 * EffectGlowTexture.Side);

        /// <summary>A hidden quad from the pool (a new one when none is free).</summary>
        public EffectQuad Take()
        {
            EffectQuad quad = _free.Count > 0 ? _free.Pop() : null;
            if (quad == null)
            {
                quad = new EffectQuad();
                _all.Add(quad);
            }

            Own(quad);

            return quad;
        }

        /// <summary>A new quad kept by its caller for good (the shots' quads), never handed back.</summary>
        public EffectQuad Keep()
        {
            var quad = new EffectQuad();
            _all.Add(quad);
            Own(quad);
            return quad;
        }

        /// <summary>Hides <paramref name="quad"/> and hands it back.</summary>
        public void Give(EffectQuad quad)
        {
            quad.Hide();
            int index = quad.PoolIndex;
            if (index >= 0)
            {
                // Swap-remove: the quads handed back are not walked by the batch any more (a long plague leaves thousands).
                EffectQuad last = _owned[_owned.Count - 1];
                _owned[index] = last;
                last.PoolIndex = index;
                _owned.RemoveAt(_owned.Count - 1);
                quad.PoolIndex = -1;
            }

            _free.Push(quad);
        }

        /// <summary>Quads taken or kept and not handed back (tests and the overlay).</summary>
        public int Owned => _owned.Count;

        /// <summary>Draws every shown quad, farthest from <paramref name="eye"/> first (once a frame).</summary>
        public void Draw(Vector3 eye, int layer = 0) => _batch.Draw(_owned, eye, layer);

        private void Own(EffectQuad quad)
        {
            quad.PoolIndex = _owned.Count;
            _owned.Add(quad);
        }

        /// <summary>Destroys the batch, the atlas, the material and the textures.</summary>
        public void Dispose()
        {
            _all.Clear();
            _owned.Clear();
            _free.Clear();
            _batch.Dispose();
            _atlas.Dispose();
            Release(_material);
            if (_white != null)
            {
                Release(_white);
            }

            if (_glow != null)
            {
                Release(_glow);
            }
        }

        /// <summary>Destroys <paramref name="target"/> (at once outside play mode, where Destroy is not allowed).</summary>
        public static void Release(Object target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
