using System;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// One entity's copy of a model whose points are refilled between two keyframes. The model's faces, uvs, colours and
    /// sub-meshes are copied once per model; afterwards only the points change, and only when the keyframes or the part do.
    /// Used for the worship sites (plan F12.5.6). No allocation a frame once the copy exists.
    /// </summary>
    public sealed class MorphedMesh : IDisposable
    {
        private Mesh _source;
        private Vector3[] _points;
        private Vector3[] _from;
        private Vector3[] _to;
        private float _part = -1f;

        /// <summary>The copy drawn (null until the first <see cref="Show"/>).</summary>
        public Mesh Mesh { get; private set; }

        /// <summary>The copy's points now (refilled in place; picking reads them through <see cref="MeshShapeCache"/>).</summary>
        public Vector3[] Points => _points;

        /// <summary>Changes whenever the points do.</summary>
        public int Version { get; private set; }

        /// <summary>Where the copy is registered for picking (its live points), or null.</summary>
        public MeshShapeCache Shapes { get; set; }

        /// <summary>
        /// The copy of <paramref name="model"/> with its points <paramref name="part"/> of the way from <paramref name="from"/> to
        /// <paramref name="to"/> (each the points of a keyframe mesh of the same count); null when they do not match the model.
        /// </summary>
        public Mesh Show(Mesh model, Vector3[] from, Vector3[] to, float part)
        {
            if (model == null || from == null || to == null)
            {
                return null;
            }

            if (model != _source)
            {
                if (Mesh != null)
                {
                    Shapes?.Remove(Mesh);
                    Destroy(Mesh);
                }

                Mesh = UnityEngine.Object.Instantiate(model);
                Mesh.name = model.name + " (morph)";
                Mesh.hideFlags = HideFlags.DontSave;
                Mesh.MarkDynamic();
                _source = model;
                _points = Mesh.vertices; // once per model
                _from = null;
                Shapes?.Put(Mesh, _points, Mesh.triangles);
            }

            if (from.Length != _points.Length || to.Length != _points.Length)
            {
                return null;
            }

            if (from == _from && to == _to && part == _part)
            {
                return Mesh;
            }

            for (int v = 0; v < _points.Length; v++)
            {
                _points[v] = from[v] + ((to[v] - from[v]) * part);
            }

            Mesh.SetVertices(_points);
            Version++;
            _from = from;
            _to = to;
            _part = part;
            return Mesh;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Mesh != null)
            {
                Shapes?.Remove(Mesh);
                Destroy(Mesh);
            }

            Mesh = null;
            _source = null;
        }

        private static void Destroy(Mesh mesh)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(mesh);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}
