using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The vertices and triangles of the model meshes, read once per mesh for picking on screen (plan F6.7: the pointer
    /// over a building or scenery). A mesh that is not readable has no shape (its views are picked by their rectangle).
    /// Owned by the <see cref="ModelViewContext"/>; also lends a screen-point buffer, so a test allocates nothing.
    /// </summary>
    public sealed class MeshShapeCache
    {
        private readonly Dictionary<Mesh, (Vector3[] Vertices, int[] Triangles)> _shapes = new Dictionary<Mesh, (Vector3[], int[])>();
        private Vector2[] _screen = new Vector2[256];
        private bool[] _visible = new bool[256];
        private float[] _depths = new float[256];

        /// <summary>The shape of <paramref name="mesh"/>; false when it has none.</summary>
        public bool TryGet(Mesh mesh, out Vector3[] vertices, out int[] triangles)
        {
            vertices = null;
            triangles = null;
            if (mesh == null)
            {
                return false;
            }

            if (!_shapes.TryGetValue(mesh, out (Vector3[] Vertices, int[] Triangles) shape))
            {
                shape = mesh.isReadable ? (mesh.vertices, mesh.triangles) : (null, null);
                _shapes[mesh] = shape;
            }

            vertices = shape.Vertices;
            triangles = shape.Triangles;
            return vertices != null && triangles != null && triangles.Length >= 3;
        }

        /// <summary>Registers the shape of a mesh whose points change in place (<paramref name="vertices"/> is kept, not copied).</summary>
        public void Put(Mesh mesh, Vector3[] vertices, int[] triangles)
        {
            if (mesh != null)
            {
                _shapes[mesh] = (vertices, triangles);
            }
        }

        /// <summary>Forgets a mesh's shape (a copy being destroyed).</summary>
        public void Remove(Mesh mesh)
        {
            if (mesh != null)
            {
                _shapes.Remove(mesh);
            }
        }

        /// <summary>A buffer of screen points for <paramref name="count"/> vertices, and whether each projected.</summary>
        public void Buffers(int count, out Vector2[] screen, out bool[] visible)
        {
            if (_screen.Length < count)
            {
                _screen = new Vector2[Mathf.NextPowerOfTwo(count)];
                _visible = new bool[_screen.Length];
                _depths = new float[_screen.Length];
            }

            screen = _screen;
            visible = _visible;
        }

        /// <summary>The depth buffer matching <see cref="Buffers"/> (call it after, with the same count).</summary>
        public float[] Depths(int count) => _depths.Length >= count ? _depths : (_depths = new float[_screen.Length]);
    }
}
