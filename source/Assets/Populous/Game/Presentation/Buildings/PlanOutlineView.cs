using System;
using Populous.Core.Spatial;
using Populous.Data.Appearance;
using Populous.Data.Definitions;
using Populous.Presentation.Entities;
using Populous.Presentation.Terrain;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Plan outlines as the original draws them: the body cells of a plan or of the build preview, each covered by the border
    /// piece <see cref="PlanOutlineTiles"/> picks from the world's BL320 page, the failing cells of a preview with the second
    /// set of pieces, and the door cell with the arrow. The tiles come from the model atlas's highlight slots, decoded as the
    /// 1.5's hardware path does (colour from the high nibble, alpha from the low one), so the plan is a soft glow blended over
    /// the land. Only body cells are drawn: a hut is 3 × 3. One mesh, rebuilt each frame in place; no allocation after
    /// creation.
    /// </summary>
    public sealed class PlanOutlineView : IDisposable
    {
        /// <summary>Most cells drawn in a frame.</summary>
        public const int MaxCells = 1024;

        /// <summary>Most body cells of one footprint.</summary>
        public const int MaxFootprintCells = 64;

        private const int VerticesPerCell = GroundOverlayCells.VerticesPerCell;
        private const int IndicesPerCell = GroundOverlayCells.IndicesPerCell;
        private const float Lift = 0.02f;
        private const float AtlasWidth = 512f;
        private const float AtlasHeight = 1024f;
        private const int TileSize = 32;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector3[] _positions = new Vector3[MaxCells * VerticesPerCell];
        private readonly Vector2[] _uvs = new Vector2[MaxCells * VerticesPerCell];
        private readonly int[] _indices = new int[MaxCells * IndicesPerCell];
        private readonly CellCoord[] _body = new CellCoord[MaxFootprintCells];
        private readonly bool[] _bad = new bool[MaxFootprintCells];
        private int _vertices;
        private int _count;
        private CameraFrame _frame;

        /// <summary>A view drawn with <paramref name="material"/> (<c>Populous/PlanOutline</c>).</summary>
        public PlanOutlineView(TerrainSampler ground, TerrainScale scale, Material material)
        {
            _ground = ground;
            _scale = scale;
            if (material == null)
            {
                throw new ArgumentNullException(nameof(material));
            }

            _mesh = new Mesh { name = "Plan outlines", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _object = new GameObject("Plan outlines") { hideFlags = HideFlags.DontSave };
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _object.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _object.SetActive(false);
        }

        /// <summary>The drawn surface (ground and sea swell); null = the ground only.</summary>
        public Populous.Presentation.Cameras.TerrainPicker Surface { get; set; }

        /// <summary>The world's model atlas (BL320 page on its left half).</summary>
        public Texture Atlas { get; set; }

        /// <summary>Starts a frame's outlines.</summary>
        public void Begin(in CameraFrame frame)
        {
            _frame = frame;
            _vertices = 0;
            _count = 0;
        }

        /// <summary>
        /// Adds the body cells of a footprint at <paramref name="anchor"/>: failing cells (a non-Ok entry of
        /// <paramref name="reasons"/>, or every cell when <paramref name="allFailing"/>) take the second set of pieces; the
        /// cell of <paramref name="door"/> (world units from the anchor cell's centre) gets the arrow when
        /// <paramref name="showDoor"/>.
        /// </summary>
        public void Add(CellCoord anchor, ReadOnlySpan<FootprintCell> cells, ReadOnlySpan<PlacementReason> reasons, bool allFailing,
            WorldOffset door, bool showDoor)
        {
            int body = 0;
            for (int i = 0; i < cells.Length && body < MaxFootprintCells; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                _body[body] = cells[i].Offset;
                _bad[body] = allFailing || (i < reasons.Length && reasons[i] != PlacementReason.Ok);
                body++;
            }

            Vector2 anchorCells = _frame.NearestCopy(new Vector2(anchor.X + 0.5f, anchor.Z + 0.5f)) - new Vector2(0.5f, 0.5f);
            for (int i = 0; i < body; i++)
            {
                CellCoord o = _body[i];
                PlanOutlineTiles.Piece(Has(body, o.X, o.Z - 1), Has(body, o.X, o.Z + 1), Has(body, o.X + 1, o.Z), Has(body, o.X - 1, o.Z),
                    Has(body, o.X - 1, o.Z - 1), Has(body, o.X + 1, o.Z - 1), Has(body, o.X + 1, o.Z + 1), Has(body, o.X - 1, o.Z + 1),
                    out int piece, out int rotation);
                int tile = (_bad[i] ? PlanOutlineTiles.InvalidBase : PlanOutlineTiles.PlanBase) + piece;
                AddCell(anchor.X + o.X, anchor.Z + o.Z, new Vector2(anchorCells.x + o.X, anchorCells.y + o.Z), tile, rotation);
            }

            if (showDoor)
            {
                int dx = FloorCells(door.RawX >> WorldCoord.SubUnitBits);
                int dz = FloorCells(door.RawZ >> WorldCoord.SubUnitBits);
                // The arrow points out of the building: −z when the door is on the −z side (unturned), and so on.
                int rotation = Math.Abs(door.RawX) > Math.Abs(door.RawZ) ? (door.RawX > 0 ? 1 : 3) : (door.RawZ > 0 ? 2 : 0);
                AddCell(anchor.X + dx, anchor.Z + dz, new Vector2(anchorCells.x + dx, anchorCells.y + dz), PlanOutlineTiles.DoorTile, rotation);
            }
        }

        /// <summary>Draws what was added this frame (hides when nothing was).</summary>
        public void End()
        {
            if (_count == 0 || Atlas == null)
            {
                _object.SetActive(false);
                return;
            }

            _block.SetTexture(MainTexId, Atlas);
            _renderer.SetPropertyBlock(_block);
            _mesh.Clear(true);
            _mesh.SetVertices(_positions, 0, _vertices);
            _mesh.SetUVs(0, _uvs, 0, _vertices);
            _mesh.SetTriangles(_indices, 0, _count, 0, false);
            _mesh.bounds = new Bounds(new Vector3(_frame.FocusCells.x, 0f, _frame.FocusCells.y), new Vector3(1e4f, 1e4f, 1e4f));
            _object.SetActive(true);
        }

        /// <summary>Stops drawing.</summary>
        public void Hide() => _object.SetActive(false);

        /// <summary>Destroys the mesh and its object (the material belongs to the caller).</summary>
        public void Dispose()
        {
            Destroy(_object);
            Destroy(_mesh);
        }

        /// <summary>
        /// The uv of corner (<paramref name="u"/>, <paramref name="v"/>) of page tile <paramref name="tile"/>'s highlight slot in
        /// the model atlas (<see cref="WorldModelAtlas.HighlightTop"/>), turned <paramref name="rotation"/> quarters (v = 1 is the
        /// tile's top, the +z edge).
        /// </summary>
        public static Vector2 TileUv(int tile, int rotation, float u, float v)
        {
            // The tile turned r quarters counter-clockwise on the ground: a ground point (u, v) shows the tile at (v, 1 − u), r times.
            for (int r = rotation & 3; r > 0; r--)
            {
                float t = u;
                u = v;
                v = 1f - t;
            }

            int slot = WorldModelAtlas.HighlightSlotOf(tile);
            if (slot < 0)
            {
                slot = 0;
            }

            float left = WorldModelAtlas.HighlightLeft + ((slot % WorldModelAtlas.HighlightColumns) * TileSize);
            float top = WorldModelAtlas.HighlightTop + ((slot / WorldModelAtlas.HighlightColumns) * TileSize);
            float x = left + 0.5f + (u * (TileSize - 1f));
            float y = top + 0.5f + ((1f - v) * (TileSize - 1f));
            return new Vector2(x / AtlasWidth, 1f - (y / AtlasHeight));
        }

        private bool Has(int body, int x, int z)
        {
            for (int i = 0; i < body; i++)
            {
                if (_body[i].X == x && _body[i].Z == z)
                {
                    return true;
                }
            }

            return false;
        }

        private void AddCell(int x, int z, Vector2 drawn, int tile, int rotation)
        {
            if (_count + IndicesPerCell > _indices.Length)
            {
                return;
            }

            // The cell's own corners, split along the terrain's diagonal: the outline is the terrain's own triangles, so
            // no fold of the ground rises through it (a finer grid of its own cut across the folds and left holes).
            int first = _vertices;
            for (int j = 0; j <= 1; j++)
            {
                for (int i = 0; i <= 1; i++)
                {
                    float height = GroundOverlayCells.PointUnits(Surface, _ground.Grid, _scale, x + i, z + j);
                    _positions[_vertices] = new Vector3(drawn.x + i, height + Lift, drawn.y + j);
                    _uvs[_vertices] = TileUv(tile, rotation, i, j);
                    _vertices++;
                }
            }

            GroundOverlayCells.Triangles(_indices, ref _count, first, _ground.Grid.Cells[x, z].IsAntiDiagonal);
        }

        private static int FloorCells(int units) =>
            units >= 0 ? (units + (MapMetrics.UnitsPerCell / 2)) / MapMetrics.UnitsPerCell : -((-units + (MapMetrics.UnitsPerCell / 2) - 1) / MapMetrics.UnitsPerCell);

        private static void Destroy(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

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
