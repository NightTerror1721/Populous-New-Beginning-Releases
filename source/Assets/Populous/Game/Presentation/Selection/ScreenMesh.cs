using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// Triangles given in screen pixels, drawn over the scene for one camera (plan F6.3): each frame the owner adds its
    /// shapes between <see cref="Begin"/> and <see cref="Draw"/>. The vertices are placed just in front of the camera's near
    /// plane and drawn with <c>Graphics.RenderMesh</c> by a material that ignores depth, which works the same in every
    /// render pipeline. The arrays are allocated once for <c>capacity</c> vertices; shapes past it are dropped.
    /// </summary>
    public sealed class ScreenMesh : IDisposable
    {
        private readonly Vector3[] _positions;
        private readonly Vector2[] _uvs;
        private readonly Color32[] _colours;
        private readonly Vector2[] _screen;
        private readonly float[] _depths;
        private readonly int[] _triangles;
        private readonly Mesh _mesh;
        private int _vertices;
        private int _indices;

        /// <summary>A mesh for up to <paramref name="capacity"/> vertices and twice as many triangles.</summary>
        public ScreenMesh(string name, int capacity)
        {
            if (capacity < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _positions = new Vector3[capacity];
            _uvs = new Vector2[capacity];
            _colours = new Color32[capacity];
            _screen = new Vector2[capacity];
            _depths = new float[capacity];
            _triangles = new int[capacity * 6];
            _mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
        }

        /// <summary>Vertices added since <see cref="Begin"/>.</summary>
        public int VertexCount => _vertices;

        /// <summary>Triangles added since <see cref="Begin"/>.</summary>
        public int TriangleCount => _indices / 3;

        /// <summary>
        /// Distance from the eye of the vertices added next (the projector's depth, as a <c>ScreenRect.Depth</c>); 0 = just in
        /// front of the near plane. A depth-tested material then lets the scene hide them.
        /// </summary>
        public float Depth { get; set; }

        /// <summary>Forgets last frame's shapes.</summary>
        public void Begin()
        {
            Depth = 0f;
            _vertices = 0;
            _indices = 0;
        }

        /// <summary>Adds a vertex at a screen pixel (origin bottom left); −1 when the mesh is full.</summary>
        public int AddVertex(Vector2 screen, Vector2 uv, Color32 colour)
        {
            if (_vertices >= _positions.Length)
            {
                return -1;
            }

            _depths[_vertices] = Depth;
            _screen[_vertices] = screen;
            _uvs[_vertices] = uv;
            _colours[_vertices] = colour;
            return _vertices++;
        }

        /// <summary>Adds a triangle of three vertices from <see cref="AddVertex"/> (ignored when one of them is −1).</summary>
        public void AddTriangle(int a, int b, int c)
        {
            if (a < 0 || b < 0 || c < 0 || _indices + 3 > _triangles.Length)
            {
                return;
            }

            _triangles[_indices++] = a;
            _triangles[_indices++] = b;
            _triangles[_indices++] = c;
        }

        /// <summary>Adds a filled axis-aligned rectangle in one colour (the whole texture, white unless the draw sets one).</summary>
        public void AddRect(float xMin, float yMin, float xMax, float yMax, Color32 colour) =>
            AddQuad(xMin, yMin, xMax, yMax, new Rect(0f, 0f, 1f, 1f), colour);

        /// <summary>Adds an axis-aligned rectangle showing <paramref name="uv"/> of the draw's texture, tinted by <paramref name="colour"/>.</summary>
        public void AddQuad(float xMin, float yMin, float xMax, float yMax, Rect uv, Color32 colour)
        {
            if (_vertices + 4 > _positions.Length)
            {
                return;
            }

            int a = AddVertex(new Vector2(xMin, yMin), new Vector2(uv.xMin, uv.yMin), colour);
            int b = AddVertex(new Vector2(xMax, yMin), new Vector2(uv.xMax, uv.yMin), colour);
            int c = AddVertex(new Vector2(xMin, yMax), new Vector2(uv.xMin, uv.yMax), colour);
            int d = AddVertex(new Vector2(xMax, yMax), new Vector2(uv.xMax, uv.yMax), colour);
            AddTriangle(a, c, b);
            AddTriangle(b, c, d);
        }

        /// <summary>
        /// Draws this frame's shapes over the scene of <paramref name="camera"/> (nothing when empty); <paramref name="properties"/>
        /// sets the texture of a sprite draw.
        /// </summary>
        public void Draw(Camera camera, Material material, MaterialPropertyBlock properties = null)
        {
            if (camera == null || material == null || _indices == 0)
            {
                return;
            }

            float distance = camera.nearClipPlane * 1.5f;
            for (int i = 0; i < _vertices; i++)
            {
                float depth = _depths[i] > distance ? _depths[i] : distance;
                _positions[i] = camera.ScreenToWorldPoint(new Vector3(_screen[i].x, _screen[i].y, depth));
            }

            _mesh.Clear(true);
            _mesh.SetVertices(_positions, 0, _vertices);
            _mesh.SetUVs(0, _uvs, 0, _vertices);
            _mesh.SetColors(_colours, 0, _vertices);
            _mesh.SetTriangles(_triangles, 0, _indices, 0, false);
            _mesh.bounds = new Bounds(camera.transform.position, new Vector3(1e5f, 1e5f, 1e5f));
            var parameters = new RenderParams(material)
            {
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                matProps = properties,
            };
            Graphics.RenderMesh(parameters, _mesh, 0, Matrix4x4.identity);
        }

        /// <summary>Destroys the mesh.</summary>
        public void Dispose()
        {
            if (_mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_mesh);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(_mesh);
            }
        }
    }
}
