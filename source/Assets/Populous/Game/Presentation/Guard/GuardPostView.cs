using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Presentation.Selection;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using UnityEngine;
using UnityEngine.Rendering;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Guard
{
    /// <summary>
    /// The local player's guard post markers (the original's <c>GUARD_POST_DISPLAY</c>): the post model (object 7 of the level
    /// bank, bound as building "guard-post" in the model set, with its fire) on every marker of <see cref="GuardPostMarkers"/>,
    /// and on the cell under the pointer while placing. At most <see cref="MaxPosts"/> (the original keeps 63).
    /// </summary>
    public sealed class GuardPostView : IDisposable
    {
        /// <summary>Most markers shown.</summary>
        public const int MaxPosts = GuardPostMarkers.MaxMarkers;

        // The markers and the placing one.
        private const int Slots = MaxPosts + 1;

        /// <summary>The model binding's definition id.</summary>
        public const string ModelId = "guard-post";

        /// <summary>The fire's loop at each post (in the original: 0xc0 while the post is silent).</summary>
        public const string FireSound = "original/guard-post";

        private readonly ModelViewContext _context;
        private readonly Transform _root;
        private readonly CellCoord[] _cells = new CellCoord[Slots];
        private readonly GameObject[] _objects = new GameObject[Slots];
        private readonly MeshRenderer[] _renderers = new MeshRenderer[Slots];
        private readonly Mesh[] _shown = new Mesh[Slots];
        private readonly Vector3[] _boxCorners = new Vector3[8];
        private CameraFrame _frame;
        private int _count;

        /// <summary>A view drawing with <paramref name="context"/>'s model materials under <paramref name="parent"/>.</summary>
        public GuardPostView(ModelViewContext context, Transform parent)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _root = new GameObject("Guard posts") { hideFlags = HideFlags.DontSave }.transform;
            if (parent != null)
            {
                _root.SetParent(parent, false);
            }
        }

        /// <summary>Markers shown in the last refresh.</summary>
        public int Count => _count;

        /// <summary>
        /// The cell under the pointer while placing a guard post (build-mode key 9), or null: the original moves a marker to it
        /// every frame (in the original: internal 10/16 at the cell centre, freed while the cell is not valid) instead of a
        /// plan highlight. The caller sets it only for a valid cell.
        /// </summary>
        public CellCoord? Placing { get; set; }

        /// <summary>Draws <paramref name="markers"/> (the posts of <paramref name="tribe"/>) for this frame's camera.</summary>
        public void Refresh(IWorldView world, GuardPostMarkers markers, TribeId tribe, in CameraFrame camera)
        {
            _count = 0;
            _frame = camera;
            if (Placing.HasValue)
            {
                AddCell(Placing.Value);
            }

            Collect(markers);
            ModelLook look = _context.LookOfId(EntityKind.Building, ModelId);
            ModelShape shape = look.Get(0, _context.LayerOf(tribe));
            var ground = new TerrainSampler(world.Map);
            MapMetrics metrics = world.Map.Metrics;
            for (int i = 0; i < Slots; i++)
            {
                if (i >= _count || shape == null || shape.IsSprite)
                {
                    if (_objects[i] != null)
                    {
                        _objects[i].SetActive(false);
                    }

                    continue;
                }

                WorldCoord centre = metrics.CellCenter(_cells[i]);
                if (!Placing.HasValue || _cells[i] != Placing.Value)
                {
                    // held: it ends a moment after the post goes (plan F14.7); the placing marker is silent
                    _context.Sounds?.Play(FireSound, EntityId.None, centre, tribe, Populous.Presentation.Effects.EffectSoundFlags.Held);
                }

                Vector2 cells = camera.NearestCopy(PersonViewContext.CellsOf(centre.RawX, centre.RawZ));
                MeshRenderer renderer = Renderer(i);
                if (_shown[i] != shape.Mesh)
                {
                    _shown[i] = shape.Mesh;
                    renderer.GetComponent<MeshFilter>().sharedMesh = shape.Mesh;
                    renderer.sharedMaterials = _context.MaterialsFor(shape.Mesh, tribe);
                }
                var origin = new Vector3(cells.x, ground.HeightAt(centre) * _context.Scale.UnitsPerHeight, cells.y);
                _objects[i].transform.localPosition = origin;
                renderer.bounds = new Bounds(origin, new Vector3(1e4f, 1e4f, 1e4f));
                _objects[i].SetActive(camera.IsInView(cells));
            }
        }

        /// <summary>
        /// The middle of the post drawn on <paramref name="cell"/> in world space (where its info popup hangs); false when none
        /// is drawn there this frame.
        /// </summary>
        public bool TryGetAnchor(CellCoord cell, out Vector3 world)
        {
            world = default;
            for (int i = 0; i < _count && i < Slots; i++)
            {
                if (_cells[i] == cell && _objects[i] != null && _objects[i].activeSelf && _shown[i] != null)
                {
                    world = _objects[i].transform.TransformPoint(_shown[i].bounds.center);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The marker drawn under <paramref name="pointer"/> (pixels, origin bottom left) nearest to the eye, as drawn in the
        /// last refresh, and its depth along the camera's forward axis; false when none is, or it lies deeper than
        /// <paramref name="maxDepth"/> (hidden by the ground). The placing marker is not picked. The original marks the post
        /// pickable, so its model queues a pick record and becomes the thing under the pointer: hover outline and popup. No
        /// allocation.
        /// </summary>
        public bool TryPick(in ScreenProjector projector, Vector2 pointer, float maxDepth, out CellCoord cell, out float depth)
        {
            cell = default;
            depth = float.MaxValue;
            bool found = false;
            for (int i = 0; i < _count && i < Slots; i++)
            {
                if (_objects[i] == null || !_objects[i].activeSelf || _shown[i] == null || (Placing.HasValue && _cells[i] == Placing.Value))
                {
                    continue;
                }

                if (HitTest(i, projector, pointer, out float hit) && hit <= maxDepth && hit < depth)
                {
                    depth = hit;
                    cell = _cells[i];
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// The mesh, atlas and placement of the marker drawn on <paramref name="cell"/> (for the hover outline); false when
        /// none is drawn there this frame.
        /// </summary>
        public bool TryGetDrawn(CellCoord cell, out Mesh mesh, out Texture atlas, out Matrix4x4 toWorld)
        {
            for (int i = 0; i < _count && i < Slots; i++)
            {
                if (_cells[i] == cell && _objects[i] != null && _objects[i].activeSelf && _shown[i] != null)
                {
                    mesh = _shown[i];
                    Material material = _renderers[i].sharedMaterial;
                    atlas = material != null ? material.mainTexture : null;
                    toWorld = _objects[i].transform.localToWorldMatrix;
                    return true;
                }
            }

            mesh = null;
            atlas = null;
            toWorld = Matrix4x4.identity;
            return false;
        }

        /// <summary>Hides every marker.</summary>
        public void Hide()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_objects[i] != null)
                {
                    _objects[i].SetActive(false);
                }
            }

            _count = 0;
        }

        /// <summary>Destroys the markers.</summary>
        public void Dispose()
        {
            if (_root == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(_root.gameObject);
            }
        }

        // The markers kept for the tribe (GuardPostMarkers).
        private void Collect(GuardPostMarkers markers)
        {
            for (int i = 0; markers != null && i < markers.Count; i++)
            {
                AddCell(markers.CellAt(i));
            }
        }

        private void AddCell(CellCoord cell)
        {
            if (_count >= Slots)
            {
                return;
            }

            for (int i = 0; i < _count; i++)
            {
                if (_cells[i] == cell)
                {
                    return;
                }
            }

            _cells[_count++] = cell;
        }

        // As ModelView.HitTest: the mesh's triangles bent and projected as drawn; a mesh with no readable shape by its box.
        private bool HitTest(int index, in ScreenProjector projector, Vector2 pointer, out float depth)
        {
            depth = float.MaxValue;
            Mesh mesh = _shown[index];
            Matrix4x4 toWorld = _objects[index].transform.localToWorldMatrix;
            if (!_context.Shapes.TryGet(mesh, out Vector3[] vertices, out int[] triangles))
            {
                return BoxHit(mesh.bounds, toWorld, projector, pointer, out depth);
            }

            _context.Shapes.Buffers(vertices.Length, out Vector2[] screen, out bool[] visible);
            float[] depths = _context.Shapes.Depths(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                visible[i] = projector.TryProject(_frame.Bend(toWorld.MultiplyPoint3x4(vertices[i])), out screen[i], out depths[i]);
            }

            bool hit = false;
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (visible[a] && visible[b] && visible[c] && ModelView.InTriangle(pointer, screen[a], screen[b], screen[c]))
                {
                    hit = true;
                    depth = Mathf.Min(depth, Mathf.Min(depths[a], Mathf.Min(depths[b], depths[c])));
                }
            }

            return hit;
        }

        private bool BoxHit(Bounds bounds, Matrix4x4 toWorld, in ScreenProjector projector, Vector2 pointer, out float depth)
        {
            depth = float.MaxValue;
            Vector3 min = bounds.min, max = bounds.max;
            for (int i = 0; i < 8; i++)
            {
                _boxCorners[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            }

            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                if (!projector.TryProject(_frame.Bend(toWorld.MultiplyPoint3x4(_boxCorners[i])), out Vector2 screen, out float d))
                {
                    return false;
                }

                xMin = Mathf.Min(xMin, screen.x);
                yMin = Mathf.Min(yMin, screen.y);
                xMax = Mathf.Max(xMax, screen.x);
                yMax = Mathf.Max(yMax, screen.y);
                depth = Mathf.Min(depth, d);
            }

            return pointer.x >= xMin && pointer.x <= xMax && pointer.y >= yMin && pointer.y <= yMax;
        }

        private MeshRenderer Renderer(int index)
        {
            if (_renderers[index] != null)
            {
                return _renderers[index];
            }

            var go = new GameObject("Guard post") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _objects[index] = go;
            _renderers[index] = renderer;
            return renderer;
        }
    }
}
