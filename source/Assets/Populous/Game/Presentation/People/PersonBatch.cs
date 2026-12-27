using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.People
{
    /// <summary>
    /// Draws every person shown this frame as one instanced call a sheet: each <see cref="PersonView"/> adds its
    /// <see cref="Instance"/> while refreshed, then <see cref="Draw"/> groups them by sheet, uploads them to one structured
    /// buffer and draws each group with <c>Populous/EntitySpriteBatch</c> (6 vertices an instance). No renderer, transform or
    /// property block per person; nothing is allocated per frame once the buffers fit the most people seen.
    /// </summary>
    public sealed class PersonBatch : IDisposable
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int MaskTexId = Shader.PropertyToID("_MaskTex");
        private static readonly int InstancesId = Shader.PropertyToID("_Instances");
        private static readonly int InstanceBaseId = Shader.PropertyToID("_InstanceBase");
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 1e6f);

        private readonly Material _material;
        private readonly Dictionary<Texture, int> _groupOf = new Dictionary<Texture, int>();
        private readonly List<Texture> _textures = new List<Texture>();
        private readonly List<Texture> _masks = new List<Texture>();
        private readonly List<MaterialPropertyBlock> _blocks = new List<MaterialPropertyBlock>();
        private Instance[] _staged = new Instance[256];
        private int[] _stagedGroup = new int[256];
        private int[] _groupCounts = new int[4];
        private int[] _groupStarts = new int[4];
        private NativeArray<Instance> _upload;
        private GraphicsBuffer _buffer;
        private int _capacity;

        /// <summary>A batch drawing with a material of <paramref name="shader"/> (<c>Populous/EntitySpriteBatch</c>).</summary>
        public PersonBatch(Shader shader)
        {
            if (shader == null)
            {
                throw new ArgumentNullException(nameof(shader));
            }

            _material = new Material(shader) { name = "People batch", hideFlags = HideFlags.DontSave };
        }

        /// <summary>True when the device can draw from a structured buffer (false in a headless run: nothing is drawn then).</summary>
        public static bool Supported => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && SystemInfo.supportsComputeShaders
            && SystemInfo.maxComputeBufferInputsVertex > 0;

        /// <summary>People added since <see cref="Begin"/>.</summary>
        public int Count { get; private set; }

        /// <summary>Sheets seen so far (one draw call each when used).</summary>
        public int GroupCount => _textures.Count;

        /// <summary>People drawn by the last <see cref="Draw"/>.</summary>
        public int LastDrawn { get; private set; }

        /// <summary>Draw calls of the last <see cref="Draw"/> (one a sheet used).</summary>
        public int LastDrawCalls { get; private set; }

        /// <summary>
        /// The group of a sheet (made the first time; a view keeps it while it shows a sprite of that sheet), drawn with its
        /// shade mask (null: none, plan F19.4.4).
        /// </summary>
        public int GroupOf(Texture texture, Texture mask = null)
        {
            if (texture == null)
            {
                throw new ArgumentNullException(nameof(texture));
            }

            if (!_groupOf.TryGetValue(texture, out int group))
            {
                group = _textures.Count;
                _textures.Add(texture);
                _masks.Add(mask != null ? mask : Texture2D.blackTexture);
                _blocks.Add(new MaterialPropertyBlock());
                _groupOf[texture] = group;
            }

            return group;
        }

        /// <summary>Starts a frame: forgets the people added for the last one.</summary>
        public void Begin() => Count = 0;

        /// <summary>Adds a person of <paramref name="group"/> to this frame.</summary>
        public void Add(int group, in Instance person)
        {
            if (Count == _staged.Length)
            {
                Array.Resize(ref _staged, Count * 2);
                Array.Resize(ref _stagedGroup, Count * 2);
            }

            _staged[Count] = person;
            _stagedGroup[Count] = group;
            Count++;
        }

        /// <summary>Draws the people added since <see cref="Begin"/>, on <paramref name="layer"/>.</summary>
        public void Draw(int layer = 0)
        {
            LastDrawn = 0;
            LastDrawCalls = 0;
            int count = Count;
            if (count == 0 || !Supported)
            {
                return;
            }

            int groups = _textures.Count;
            if (_groupCounts.Length < groups)
            {
                _groupCounts = new int[groups * 2];
                _groupStarts = new int[groups * 2];
            }

            Array.Clear(_groupCounts, 0, groups);
            for (int i = 0; i < count; i++)
            {
                _groupCounts[_stagedGroup[i]]++;
            }

            int start = 0;
            for (int g = 0; g < groups; g++)
            {
                _groupStarts[g] = start;
                start += _groupCounts[g];
            }

            Ensure(count);
            for (int i = 0; i < count; i++)
            {
                _upload[_groupStarts[_stagedGroup[i]]++] = _staged[i];
            }

            _buffer.SetData(_upload, 0, 0, count);
            start = 0;
            for (int g = 0; g < groups; g++)
            {
                start += Submit(g, start, _groupCounts[g], layer);
            }

            LastDrawn = count;
        }

        /// <summary>The upload array with room for <paramref name="count"/> people (a job fills it, plan F18.1 P6).</summary>
        public NativeArray<Instance> UploadFor(int count)
        {
            Ensure(Math.Max(1, count));
            return _upload;
        }

        /// <summary>
        /// Draws the first <paramref name="count"/> people of the upload array, already grouped: <paramref name="groupCounts"/>[g]
        /// people of group g, in group order (what <see cref="PersonGroupJob"/> leaves).
        /// </summary>
        public void DrawUploaded(int count, NativeArray<int> groupCounts, int layer = 0)
        {
            LastDrawn = 0;
            LastDrawCalls = 0;
            Count = 0;
            if (count == 0 || !Supported)
            {
                return;
            }

            _buffer.SetData(_upload, 0, 0, count);
            int start = 0;
            int groups = Math.Min(groupCounts.Length, _textures.Count);
            for (int g = 0; g < groups; g++)
            {
                start += Submit(g, start, groupCounts[g], layer);
            }

            LastDrawn = count;
        }

        // One draw call for the n people of group g from start; returns n.
        private int Submit(int g, int start, int n, int layer)
        {
            if (n == 0)
            {
                return 0;
            }

            MaterialPropertyBlock block = _blocks[g];
            block.SetTexture(MainTexId, _textures[g]);
            block.SetTexture(MaskTexId, _masks[g]);
            block.SetBuffer(InstancesId, _buffer);
            block.SetInteger(InstanceBaseId, start);
            var parameters = new RenderParams(_material)
            {
                layer = layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = Everywhere,
                matProps = block,
            };
            Graphics.RenderPrimitives(parameters, MeshTopology.Triangles, 6, n);
            LastDrawCalls++;
            return n;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _buffer?.Release();
            _buffer = null;
            if (_upload.IsCreated)
            {
                _upload.Dispose();
            }

            _capacity = 0;
            if (_material != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_material);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_material);
                }
            }
        }

        // Room for `people` instances on the GPU and in the upload array, grown by doubling.
        private void Ensure(int people)
        {
            if (people <= _capacity)
            {
                return;
            }

            int capacity = Math.Max(people, Math.Max(256, _capacity * 2));
            _buffer?.Release();
            if (_upload.IsCreated)
            {
                _upload.Dispose();
            }

            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, Marshal.SizeOf<Instance>());
            _upload = new NativeArray<Instance>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _capacity = capacity;
        }

        /// <summary>One person as <c>Populous/EntitySpriteBatch</c> reads it (64 bytes).</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Instance
        {
            /// <summary>The foot, world space before the bend (xyz), and the fade (w: 0 solid … 1 gone).</summary>
            public Vector4 Foot;

            /// <summary>Left, bottom (Unity units from the foot), width and height of the quad.</summary>
            public Vector4 Quad;

            /// <summary>Lower-left uv and size in uv of the sprite's cell in its sheet.</summary>
            public Vector4 UvRect;

            /// <summary>The sea line along the camera's up from the foot (x, 0 = none) and the depth pull towards the eye, cells (y).</summary>
            public Vector4 Extra;
        }
    }
}
