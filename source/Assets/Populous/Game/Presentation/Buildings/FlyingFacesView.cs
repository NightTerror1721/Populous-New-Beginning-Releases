using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Data.Definitions;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Draws the faces broken off buildings (<see cref="FlyingFaces"/>): each face is its building model's own polygon (a
    /// breaking statue's: its scenery model's), cut from that mesh, turned to the model's heading round the face's centre, spun
    /// by its yaw, tilt and roll and drawn double-sided where the simulation puts it, sliding one turn behind; a face flying as
    /// its wooden frame shows tile 0xfa instead of its own texture. One dynamic mesh per art set, filled every frame from
    /// preallocated arrays: no allocation per frame (each building mesh is read once, the first time one of its faces flies).
    /// </summary>
    public sealed class FlyingFacesView : IDisposable
    {
        /// <summary>
        /// The tile a face flying as its frame is drawn with (in the original: mode 7, stored 0xfb; the draw list holds tile +
        /// 1 as for every other face, so the tile is 0xfa, the wooden frame; 0xfb is the first tribe's checker).
        /// </summary>
        public const int FrameTile = 0xfa;

        private const int MaxVertices = FlyingFaces.Capacity * 4;
        private const int MaxIndices = FlyingFaces.Capacity * 6;
        private const float DegreesPerStep = 360f / Angle.StepsPerTurn;
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int CullBackId = Shader.PropertyToID("_CullBack");
        private static readonly int CoverageAtVertexId = Shader.PropertyToID("_CoverageAtVertex");

        private readonly ModelViewContext _context;
        private readonly Dictionary<Mesh, MeshFaces> _meshes = new Dictionary<Mesh, MeshFaces>();
        private readonly Batch[] _batches = new Batch[ModelViewContext.ColourSlots];

        /// <summary>A view drawing with the model materials of <paramref name="context"/>.</summary>
        public FlyingFacesView(ModelViewContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>Faces drawn by the last refresh (tests and the debug panel).</summary>
        public int Drawn { get; private set; }

        /// <summary>Fills and draws the faces for this frame; <paramref name="alpha"/> = the run's progress into the next tick.</summary>
        public void Refresh(IWorldView world, in CameraFrame frame, float alpha)
        {
            Drawn = 0;
            for (int b = 0; b < _batches.Length; b++)
            {
                if (_batches[b] != null)
                {
                    _batches[b].Begin();
                }
            }

            if (world == null || world.Faces == null)
            {
                return;
            }

            int ticksPerTurn = Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            long tick = Math.Max(0, world.Tick - 1);
            float slide = Mathf.Clamp01(((tick % ticksPerTurn) + Mathf.Clamp01(alpha)) / ticksPerTurn);
            IFlyingFacesView faces = world.Faces;
            float unitsPerHeight = _context.Scale.UnitsPerHeight;
            for (int i = 0; i < faces.Count; i++)
            {
                ref readonly FlyingFace face = ref faces[i];
                BuildingFaceSet set = face.Body ? world.Definitions.Source.Units[face.Definition.Value].Body?.Faces(face.Look)
                    : face.Scenery ? world.Definitions.Source.Scenery[face.Definition.Value].Faces
                    : world.Definitions.Building(face.Definition).Definition.FacesOf(face.Look, face.Layer);
                if (set == null || face.Index < 0 || face.Index >= set.Count || !set.IsDrawn(face.Index))
                {
                    continue;
                }

                // A statue's face comes from its scenery model (the breakable look is the same object, 0x9d).
                // A body's face is drawn from its pose's model in its owner's colours (the face set holds where it starts).
                ModelShape shape = face.Body ? _context.LookOf(EntityKind.Unit, face.Definition, 0).Get(face.Look, face.Layer)
                    : face.Scenery ? _context.LookOf(EntityKind.Scenery, face.Definition, 0).Get(0, 0)
                    : _context.LookOf(EntityKind.Building, face.Definition, 0).Get(face.Look, face.Layer);
                MeshFaces source = shape != null && !shape.IsSprite ? FacesOf(shape.Mesh, set) : null;
                if (source == null || source.Starts[face.Index] < 0)
                {
                    continue;
                }

                Batch batch = BatchOf(face.Owner);
                if (batch == null || batch.Vertices + 4 > MaxVertices)
                {
                    continue;
                }

                Vector3 at = Populous.Presentation.Effects.EffectViewSystem.Slide(face.PreviousX, face.PreviousY, face.PreviousZ, face.X, face.Y, face.Z, slide);
                Vector2 cells = frame.NearestCopy(new Vector2(at.x, at.z));
                var centre = new Vector3(cells.x, at.y * unitsPerHeight, cells.y);
                Quaternion turn = Quaternion.Euler(0f, face.ModelHeading * DegreesPerStep, 0f);
                Quaternion spin = Quaternion.AngleAxis(-Lerp(face.PreviousYaw, face.Yaw, slide) * DegreesPerStep, Vector3.up)
                    * Quaternion.AngleAxis(Lerp(face.PreviousRoll, face.Roll, slide) * DegreesPerStep, Vector3.forward)
                    * Quaternion.AngleAxis(Lerp(face.PreviousPitch, face.Pitch, slide) * DegreesPerStep, Vector3.right);
                batch.Add(source, source.Starts[face.Index], set.Corners(face.Index), centre, spin * turn, face.Frame);
                Drawn++;
            }

            for (int b = 0; b < _batches.Length; b++)
            {
                _batches[b]?.Draw(frame);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            for (int b = 0; b < _batches.Length; b++)
            {
                _batches[b]?.Dispose();
                _batches[b] = null;
            }

            _meshes.Clear();
        }

        /// <summary>
        /// The first vertex of each face of <paramref name="set"/> in its building mesh (−1 for a hidden face): the model
        /// importer writes each drawn face's corners one after the other in the model's order and leaves the hidden ones out.
        /// False when the corners do not add up to <paramref name="vertexCount"/> (a mesh of another model).
        /// </summary>
        public static bool FaceStarts(BuildingFaceSet set, int vertexCount, int[] starts)
        {
            if (set == null || starts == null || starts.Length < set.Count)
            {
                return false;
            }

            int next = 0;
            for (int f = 0; f < set.Count; f++)
            {
                starts[f] = set.IsDrawn(f) ? next : -1;
                next += set.IsDrawn(f) ? set.Corners(f) : 0;
            }

            return next == vertexCount;
        }

        // An angle a turn ago to now, the short way round, in steps.
        private static float Lerp(int from, int to, float t)
        {
            int d = ((to - from + (Angle.StepsPerTurn / 2)) & Angle.StepMask) - (Angle.StepsPerTurn / 2);
            return from + (d * t);
        }

        private Batch BatchOf(TribeId owner)
        {
            Material source = _context.MaterialFor(owner);
            for (int b = 0; b < _batches.Length; b++)
            {
                if (_batches[b] != null && _batches[b].Source == source)
                {
                    return _batches[b];
                }
            }

            for (int b = 0; b < _batches.Length; b++)
            {
                if (_batches[b] == null)
                {
                    _batches[b] = new Batch(source);
                    _batches[b].Begin();
                    return _batches[b];
                }
            }

            return null;
        }

        // The vertices of each drawn face of a building mesh (the importer writes a drawn face's corners one after the other,
        // in the model's order, hidden faces left out), read once.
        private MeshFaces FacesOf(Mesh mesh, BuildingFaceSet set)
        {
            if (mesh == null)
            {
                return null;
            }

            if (_meshes.TryGetValue(mesh, out MeshFaces cached))
            {
                return cached;
            }

            MeshFaces faces = null;
            if (mesh.isReadable)
            {
                var starts = new int[set.Count];
                if (FaceStarts(set, mesh.vertexCount, starts))
                {
                    var uv1 = new List<Vector2>(mesh.vertexCount);
                    mesh.GetUVs(1, uv1);
                    faces = new MeshFaces(starts, mesh.vertices, mesh.uv, mesh.colors32, uv1.Count == mesh.vertexCount ? uv1.ToArray() : null);
                }
            }

            _meshes[mesh] = faces;
            return faces;
        }

        private sealed class MeshFaces
        {
            public MeshFaces(int[] starts, Vector3[] positions, Vector2[] uvs, Color32[] colours, Vector2[] stages)
            {
                Starts = starts;
                Positions = positions;
                Uvs = uvs;
                Colours = colours != null && colours.Length == positions.Length ? colours : null;
                Stages = stages;
            }

            public int[] Starts { get; }

            public Vector3[] Positions { get; }

            public Vector2[] Uvs { get; }

            public Color32[] Colours { get; }

            public Vector2[] Stages { get; }
        }

        // One owner's faces: a dynamic mesh drawn double-sided with a copy of that owner's model material (its tribe colours).
        private sealed class Batch : IDisposable
        {
            private static readonly Vector2[] FrameCorners =
            {
                new Vector2(0.5f, 0.5f), new Vector2(31.5f, 0.5f), new Vector2(31.5f, 31.5f), new Vector2(0.5f, 31.5f),
            };

            private readonly Mesh _mesh;
            private static readonly int MaskTexId = Shader.PropertyToID("_MaskTex");
            private readonly Material _material;
            private readonly Vector3[] _positions = new Vector3[MaxVertices];
            private readonly Vector2[] _uvs = new Vector2[MaxVertices];
            private readonly Vector2[] _stages = new Vector2[MaxVertices];
            private readonly Color32[] _colours = new Color32[MaxVertices];
            private readonly int[] _indices = new int[MaxIndices];
            private int _indexCount;

            public Batch(Material source)
            {
                Source = source;
                _material = new Material(source) { name = "Flying faces", hideFlags = HideFlags.DontSave };
                _material.SetFloat(CullId, (float)CullMode.Off);
                _material.SetFloat(CullBackId, 0f);
                // One mesh at the world's origin for faces all over the map: the horizon fade must not take that origin's
                // distance (which hid every face away from cell 0, 0).
                _material.SetFloat(CoverageAtVertexId, 1f);
                _material.SetFloat(ModelViewContext.FogMoverId, 1f);
                _mesh = new Mesh { name = "Flying faces", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
            }

            public Material Source { get; }

            public int Vertices { get; private set; }

            public void Begin()
            {
                Vertices = 0;
                _indexCount = 0;
            }

            public void Add(MeshFaces source, int start, int corners, Vector3 centre, Quaternion rotation, bool frame)
            {
                Vector3 middle = Vector3.zero;
                for (int c = 0; c < corners; c++)
                {
                    middle += source.Positions[start + c];
                }

                middle /= corners;
                int first = Vertices;
                for (int c = 0; c < corners; c++)
                {
                    int v = first + c;
                    _positions[v] = centre + (rotation * (source.Positions[start + c] - middle));
                    if (frame)
                    {
                        Vector2 texel = FrameCorners[c];
                        _uvs[v] = new Vector2((((FrameTile % 8) * 32) + texel.x) / 512f, 1f - ((((FrameTile / 8) * 32) + texel.y) / 1024f));
                        _colours[v] = new Color32(255, 0, 0, 255); // keyed (mode 7), opaque
                    }
                    else
                    {
                        _uvs[v] = source.Uvs[start + c];
                        _colours[v] = source.Colours != null ? source.Colours[start + c] : new Color32(0, 0, 0, 255);
                    }

                    // No stage bits: drawn whole (the frame look is the tile, not the shader's edges).
                    _stages[v] = new Vector2(0f, source.Stages != null ? source.Stages[start + c].y : c);
                }

                _indices[_indexCount++] = first;
                _indices[_indexCount++] = first + 1;
                _indices[_indexCount++] = first + 2;
                if (corners == 4)
                {
                    _indices[_indexCount++] = first;
                    _indices[_indexCount++] = first + 2;
                    _indices[_indexCount++] = first + 3;
                }

                Vertices += corners;
            }

            public void Draw(in CameraFrame frame)
            {
                _mesh.Clear();
                if (Vertices == 0)
                {
                    return;
                }

                _material.mainTexture = Source.mainTexture;
                _material.SetTexture(MaskTexId, Source.GetTexture(MaskTexId));
                _mesh.SetVertices(_positions, 0, Vertices);
                _mesh.SetUVs(0, _uvs, 0, Vertices);
                _mesh.SetUVs(1, _stages, 0, Vertices);
                _mesh.SetColors(_colours, 0, Vertices);
                _mesh.SetTriangles(_indices, 0, _indexCount, 0, false);
                _mesh.bounds = new Bounds(frame.Position, Vector3.one * (4f * Mathf.Max(64f, frame.MapCells)));
                Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, 0);
            }

            public void Dispose()
            {
                Release(_mesh);
                Release(_material);
            }

            private static void Release(UnityEngine.Object target)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(target);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }
    }
}
