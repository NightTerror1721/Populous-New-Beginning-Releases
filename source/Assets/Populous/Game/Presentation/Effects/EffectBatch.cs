using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// Draws the shown quads of a pool as one mesh in one draw call a frame: their textures come from the pages of an
    /// <see cref="EffectAtlas"/> (a texture array; each vertex carries its page), so the number of sprites, flies, sparks or
    /// smokes does not matter. The quads are sorted farthest first by their distance to the eye, as Unity sorted the
    /// transparent renderers one by one before, so the blend order holds across the batch whatever page each is on; each vertex
    /// carries its quad's foot and depth pull for <c>Populous/EffectParticle</c>. Nothing is allocated per frame once its
    /// buffers fit the most quads seen.
    /// </summary>
    internal sealed class EffectBatch : IDisposable
    {
        private const int IndexBits = 20;
        private const long IndexMask = (1L << IndexBits) - 1;
        private const float DepthSteps = 4096f;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 1e6f);

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
        };

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        private readonly EffectAtlas _atlas;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private Mesh _mesh;
        private NativeArray<Vertex> _vertices;
        private int _capacity;
        private long[] _keys = new long[256];
        private int[] _pageOf = new int[256];
        private Vector4[] _uvOf = new Vector4[256];

        /// <summary>A batch drawing with <paramref name="material"/> from <paramref name="atlas"/>.</summary>
        public EffectBatch(EffectAtlas atlas, Material material)
        {
            _atlas = atlas;
            _material = material;
        }

        /// <summary>Quads drawn by the last <see cref="Draw"/> (tests and the overlay).</summary>
        public int LastDrawn { get; private set; }

        /// <summary>Draw calls of the last <see cref="Draw"/> (one when anything is drawn).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>Draws every visible quad of <paramref name="quads"/> for the camera at <paramref name="eye"/>, on <paramref name="layer"/>.</summary>
        public void Draw(List<EffectQuad> quads, Vector3 eye, int layer)
        {
            LastDrawn = 0;
            LastDrawCalls = 0;
            int count = quads.Count;
            if (count == 0)
            {
                return;
            }

            if (_keys.Length < count)
            {
                int size = Math.Max(count, _keys.Length * 2);
                _keys = new long[size];
                _pageOf = new int[size];
                _uvOf = new Vector4[size];
            }

            // The quads drawn and their sort keys: farther first, then the pool's order (unique, so the order never flickers).
            int shown = 0;
            for (int i = 0; i < count; i++)
            {
                EffectQuad quad = quads[i];
                if (!quad.Visible || !_atlas.TryGet(quad.Texture, out Vector4 uv, out int page))
                {
                    continue;
                }

                Vector3[] c = quad.Corners;
                Vector3 centre = (c[0] + c[1] + c[2] + c[3]) * 0.25f;
                float distance = (centre - eye).magnitude;
                long depth = (long)(-distance * DepthSteps);
                _keys[shown] = (depth << IndexBits) | (uint)i;
                _pageOf[i] = page;
                _uvOf[i] = uv;
                shown++;
            }

            if (shown == 0)
            {
                return;
            }

            Sort(_keys, 0, shown - 1);
            Ensure(shown);
            for (int k = 0; k < shown; k++)
            {
                int i = (int)(_keys[k] & IndexMask);
                Write(k, quads[i], _uvOf[i], _pageOf[i]);
            }

            _mesh.SetVertexBufferData(_vertices, 0, 0, shown * 4, 0, Quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, shown * 6) { bounds = Everywhere, vertexCount = shown * 4 }, Quiet);
            _block.SetTexture(MainTexId, _atlas.Pages);
            var parameters = new RenderParams(_material)
            {
                layer = layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = Everywhere,
                matProps = _block,
            };
            Graphics.RenderMesh(parameters, _mesh, 0, Matrix4x4.identity);
            LastDrawCalls = 1;
            LastDrawn = shown;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_vertices.IsCreated)
            {
                _vertices.Dispose();
            }

            if (_mesh != null)
            {
                EffectQuadPool.Release(_mesh);
                _mesh = null;
            }

            _capacity = 0;
        }

        private void Write(int slot, EffectQuad quad, Vector4 uv, int page)
        {
            Vector3[] corners = quad.Corners;
            Color32 colour = quad.Colour;
            Vector4 foot = quad.Foot;
            int v = slot * 4;
            for (int c = 0; c < 4; c++)
            {
                _vertices[v + c] = new Vertex
                {
                    Position = corners[c],
                    Colour = colour,
                    Uv = new Vector3(uv.x + ((c & 1) * uv.z), uv.y + ((c >> 1) * uv.w), page),
                    Foot = foot,
                };
            }
        }

        // Sorts keys[lo..hi] ascending in place: Unity's Mono allocates in Array.Sort(long[], int, int) on every call.
        // Quicksort on the median of three, insertion sort under 16 keys, recursing into the smaller side only.
        private static void Sort(long[] keys, int lo, int hi)
        {
            while (hi - lo >= 16)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (keys[mid] < keys[lo])
                {
                    Swap(keys, mid, lo);
                }

                if (keys[hi] < keys[lo])
                {
                    Swap(keys, hi, lo);
                }

                if (keys[hi] < keys[mid])
                {
                    Swap(keys, hi, mid);
                }

                long pivot = keys[mid];
                int i = lo;
                int j = hi;
                while (i <= j)
                {
                    while (keys[i] < pivot)
                    {
                        i++;
                    }

                    while (keys[j] > pivot)
                    {
                        j--;
                    }

                    if (i <= j)
                    {
                        Swap(keys, i, j);
                        i++;
                        j--;
                    }
                }

                if (j - lo < hi - i)
                {
                    Sort(keys, lo, j);
                    lo = i;
                }
                else
                {
                    Sort(keys, i, hi);
                    hi = j;
                }
            }

            for (int i = lo + 1; i <= hi; i++)
            {
                long key = keys[i];
                int j = i - 1;
                while (j >= lo && keys[j] > key)
                {
                    keys[j + 1] = keys[j];
                    j--;
                }

                keys[j + 1] = key;
            }
        }

        private static void Swap(long[] keys, int a, int b)
        {
            long t = keys[a];
            keys[a] = keys[b];
            keys[b] = t;
        }

        // Room for `quads` quads: the vertex buffer and the fixed index pattern (0 2 1, 1 2 3 a quad) grow by doubling.
        private void Ensure(int quads)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Effects batch", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
            }

            if (quads <= _capacity)
            {
                return;
            }

            int capacity = Math.Max(quads, Math.Max(256, _capacity * 2));
            if (_vertices.IsCreated)
            {
                _vertices.Dispose();
            }

            _vertices = new NativeArray<Vertex>(capacity * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            var indices = new NativeArray<int>(capacity * 6, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            for (int q = 0; q < capacity; q++)
            {
                int i = q * 6;
                int v = q * 4;
                indices[i] = v;
                indices[i + 1] = v + 2;
                indices[i + 2] = v + 1;
                indices[i + 3] = v + 1;
                indices[i + 4] = v + 2;
                indices[i + 5] = v + 3;
            }

            _mesh.subMeshCount = 1;
            _mesh.SetVertexBufferParams(capacity * 4, Layout);
            _mesh.SetIndexBufferParams(capacity * 6, IndexFormat.UInt32);
            _mesh.SetIndexBufferData(indices, 0, 0, capacity * 6, Quiet);
            _mesh.bounds = Everywhere;
            indices.Dispose();
            _capacity = capacity;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public Color32 Colour;
            public Vector3 Uv;
            public Vector4 Foot;
        }
    }
}
