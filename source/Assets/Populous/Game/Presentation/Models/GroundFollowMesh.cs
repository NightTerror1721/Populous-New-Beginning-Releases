using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The others stay at the building's height. So a hut over land raised on one side leans and stretches with it until it
    /// settles (or explodes). One per view, made on first use: a copy of the shape's mesh whose vertices are worked out each
    /// frame the building is uneven, at most once a tick, and uploaded only when one moved (no allocation after the first).
    /// </summary>
    internal sealed class GroundFollowMesh
    {
        private Mesh _source;
        private Mesh _mesh;
        private Vector3[] _base;
        private Vector3[] _bent;
        private long _tick = -1;
        private Vector2 _originCells;
        private Quaternion _rotation;
        private float _originY;
        private bool _wasBent;
        private int _version;
        private bool _uploaded;

        /// <summary>The bent copy (null before the first <see cref="Bend"/>).</summary>
        public Mesh Mesh => _mesh;

        /// <summary>
        /// Bends a copy of <paramref name="source"/> for a model at <paramref name="originCells"/> (cells of the simulation's
        /// map, the model's origin after its placement offset), turned by <paramref name="rotation"/>, standing at
        /// <paramref name="originY"/> (Unity units), <paramref name="unitsPerHeight"/> Unity units a height unit. True when
        /// at least one vertex moved off the model's own height. The ground changes at most once a tick: a second call in the
        /// same tick for the same model and place keeps the last bend.
        /// </summary>
        public bool Bend(IWorldView world, Mesh source, Vector2 originCells, Quaternion rotation, float originY, float unitsPerHeight) =>
            Bend(world, source, null, 0, originCells, rotation, originY, unitsPerHeight);

        /// <summary>
        /// As above for a source whose points change under the same mesh (a worship site's morphed copy, plan F12.5.6):
        /// <paramref name="points"/> are its points now, <paramref name="version"/> changes whenever they do.
        /// </summary>
        public bool Bend(IWorldView world, Mesh source, Vector3[] points, int version, Vector2 originCells, Quaternion rotation, float originY,
            float unitsPerHeight)
        {
            bool reread = false;
            if (source != _source)
            {
                Take(source);
                _version = version;
            }
            else if (points != null && version != _version && points.Length == _base.Length)
            {
                System.Array.Copy(points, _base, _base.Length);
                _version = version;
                reread = true;
            }

            if (!reread && world.Tick == _tick && originCells == _originCells && rotation == _rotation && originY == _originY)
            {
                return _wasBent;
            }

            _tick = world.Tick;
            _originCells = originCells;
            _rotation = rotation;
            _originY = originY;

            MapMetrics metrics = world.Map.Metrics;
            var sampler = new TerrainSampler(world.Map);
            IFootprintMapView footprints = world.Footprints;
            bool bent = false;
            bool moved = !_uploaded || reread;
            for (int i = 0; i < _base.Length; i++)
            {
                Vector3 local = _base[i];
                Vector3 turned = rotation * local;
                float x = (originCells.x + turned.x) * MapMetrics.UnitsPerCell;
                float z = (originCells.y + turned.z) * MapMetrics.UnitsPerCell;
                WorldCoord point = metrics.Wrap(WorldCoord.FromUnits(Mathf.FloorToInt(x), Mathf.FloorToInt(z)));
                Vector3 vertex = local;
                if (footprints[metrics.CellOf(point)].GroundChanged)
                {
                    float ground = sampler.HeightAt(point) * unitsPerHeight;
                    vertex = new Vector3(local.x, local.y + ground - originY, local.z);
                    bent |= !Mathf.Approximately(ground, originY);
                }

                moved |= vertex != _bent[i];
                _bent[i] = vertex;
            }

            _wasBent = bent;
            if (!moved)
            {
                return bent; // the ground under it did not change this tick: the copy already holds this bend
            }

            _uploaded = true;
            _mesh.SetVertices(_bent);
            // The box covers the bent vertices too (culling and picking read it), never less than the shape's own.
            _mesh.RecalculateBounds();
            Bounds box = _mesh.bounds;
            box.Encapsulate(_source.bounds);
            _mesh.bounds = box;
            return bent;
        }

        /// <summary>Frees the copy (the view is pooled or destroyed).</summary>
        public void Release()
        {
            if (_mesh != null)
            {
                Object.Destroy(_mesh);
            }

            _mesh = null;
            _source = null;
            _tick = -1;
            _uploaded = false;
            _base = null;
            _bent = null;
        }

        private void Take(Mesh source)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Ground-follow model", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
            }

            _source = source;
            _tick = -1;
            _uploaded = false;
            _base = source.vertices;
            _bent = new Vector3[_base.Length];
            _mesh.Clear();
            _mesh.indexFormat = source.indexFormat;
            _mesh.vertices = _base;
            _mesh.colors = source.colors;
            _mesh.uv = source.uv;
            _mesh.uv2 = source.uv2;
            _mesh.subMeshCount = source.subMeshCount;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                _mesh.SetTriangles(source.GetTriangles(s), s);
            }
        }
    }
}
