using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Appearance;
using Populous.Presentation.Entities;
using Populous.Presentation.Terrain;
using Populous.Simulation.Selection;
using Populous.Simulation.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The selection box drawn on the terrain: the same <see cref="GroundBox"/> the simulation evaluates, as a translucent
    /// floor bent with the planet like the land (<c>Populous/GroundOverlay</c>). The floor is the terrain's own triangles under
    /// the box (<see cref="GroundOverlayCells"/>: every cell the box touches, its corners at the drawn heights, split along the
    /// terrain's diagonal), cut to the box's rectangle in the shader: a grid of its own, turned with the camera, cut across the
    /// terrain's folds and sank under the ridges, leaving holes. One mesh, rebuilt in place while dragging; no allocation after
    /// the first build. It also gives the box's leftmost and rightmost corners on screen, where the beam lands.
    /// </summary>
    public sealed class GroundBoxView : IDisposable
    {
        /// <summary>
        /// Cells the mesh holds from the start: a box of the original's largest side (20 cells) turned 45° touches at most
        /// 30 × 30. A larger box (a match without the side limit, <c>BoxMaxSideUnits</c> 0) grows the buffers once.
        /// </summary>
        public const int MaxCells = 32 * 32;

        private const float Lift = 0.01f;
        private static readonly int ColourId = Shader.PropertyToID("_Colour");
        private static readonly int LineColourId = Shader.PropertyToID("_LineColour");
        private static readonly int CellLinesId = Shader.PropertyToID("_CellLines");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int TileRectId = Shader.PropertyToID("_TileRect");
        private static readonly int TiledId = Shader.PropertyToID("_Tiled");
        private static readonly int BoxOriginId = Shader.PropertyToID("_BoxOrigin");
        private static readonly int BoxAxesId = Shader.PropertyToID("_BoxAxes");

        /// <summary>The original adds the cell edges inside the box when both sides are longer than this (two cells).</summary>
        public const int CellLinesFromUnits = 2 * MapMetrics.UnitsPerCell;

        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly MapMetrics _metrics;
        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private Vector3[] _positions = new Vector3[MaxCells * GroundOverlayCells.VerticesPerCell];
        private int[] _triangles = new int[MaxCells * GroundOverlayCells.IndicesPerCell];
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Vector2[] _screenCorners = new Vector2[4];
        private readonly bool _showLines;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        /// <summary>A view over <paramref name="ground"/>, drawn with <paramref name="material"/> (its colour from the style).</summary>
        public GroundBoxView(TerrainSampler ground, TerrainScale scale, MapMetrics metrics, Material material, SelectionStyle style,
            Transform parent = null)
        {
            _ground = ground; // a struct: its constructor already refuses a null grid
            _scale = scale;
            _metrics = metrics;
            _material = material != null ? material : throw new ArgumentNullException(nameof(material));
            if (style != null)
            {
                _material.SetColor(ColourId, style.BoxColour);
                _material.SetColor(LineColourId, style.BoxLineColour);
            }

            _showLines = style != null && style.ShowBoxCellLines;

            _mesh = new Mesh { name = "Selection box", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _object = new GameObject("Selection box") { hideFlags = HideFlags.DontSave };
            if (parent != null)
            {
                _object.transform.SetParent(parent, false);
            }

            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _object.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _object.SetActive(false);
        }

        /// <summary>
        /// The drawn surface (ground and sea swell) to lay the box on; null = the ground only, which the swelling sea
        /// covers (the box then shows on land only).
        /// </summary>
        public Populous.Presentation.Cameras.TerrainPicker Surface { get; set; }

        /// <summary>
        /// The world's model atlas: when set, the floor is the original's box tile (page tile 0x0f, one per cell) decoded like
        /// the plan highlights (<see cref="WorldModelAtlas.SelectionSlot"/>: al tint at alpha (index &amp; 15) · 17), as the
        /// 1.5 draws it; null = the style's flat colour.
        /// </summary>
        public Texture Atlas { get; set; }

        /// <summary>True while the box is drawn.</summary>
        public bool IsShown => _object != null && _object.activeSelf;

        /// <summary>
        /// The point at <paramref name="u"/>, <paramref name="v"/> (0 … 1 along the box's right and forward sides), in world
        /// units from the map's origin, not wrapped: the corner plus the two sides along the box's axes, with the same
        /// trigonometry as <see cref="GroundBox"/>.
        /// </summary>
        public static Vector2 PointUnits(in GroundBox box, float u, float v)
        {
            float cos = box.Heading.Cos().Raw / (float)Fixed32.OneRaw;
            float sin = box.Heading.Sin().Raw / (float)Fixed32.OneRaw;
            float right = u * box.SideRight;
            float forward = v * box.SideForward;
            float x = (box.Corner.RawX / (float)WorldCoord.SubUnitsPerUnit) + (right * cos) + (forward * sin);
            float z = (box.Corner.RawZ / (float)WorldCoord.SubUnitsPerUnit) - (right * sin) + (forward * cos);
            return new Vector2(x, z);
        }

        /// <summary>
        /// The cells (not wrapped) whose squares <paramref name="box"/> may overlap: those of its bounding rectangle, from
        /// <paramref name="minX"/>, <paramref name="minZ"/> to <paramref name="maxX"/>, <paramref name="maxZ"/> inclusive.
        /// </summary>
        public static void CellRange(in GroundBox box, out int minX, out int minZ, out int maxX, out int maxZ)
        {
            minX = int.MaxValue;
            minZ = int.MaxValue;
            maxX = int.MinValue;
            maxZ = int.MinValue;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 cells = PointUnits(box, corner & 1, corner >> 1) / MapMetrics.UnitsPerCell;
                minX = Math.Min(minX, Mathf.FloorToInt(cells.x));
                minZ = Math.Min(minZ, Mathf.FloorToInt(cells.y));
                maxX = Math.Max(maxX, Mathf.CeilToInt(cells.x) - 1);
                maxZ = Math.Max(maxZ, Mathf.CeilToInt(cells.y) - 1);
            }

            maxX = Math.Max(maxX, minX);
            maxZ = Math.Max(maxZ, minZ);
        }

        /// <summary>
        /// Whether the square of cell (<paramref name="cellX"/>, <paramref name="cellZ"/>) (not wrapped, inside
        /// <see cref="CellRange"/>) overlaps <paramref name="box"/>: no corner of it lies past the same side of the box along
        /// either of the box's axes (the cell's own axes are the range's).
        /// </summary>
        public static bool Touches(in GroundBox box, int cellX, int cellZ)
        {
            Vector2 origin = PointUnits(box, 0f, 0f) / MapMetrics.UnitsPerCell;
            Vector2 right = (PointUnits(box, 1f, 0f) / MapMetrics.UnitsPerCell) - origin;
            Vector2 forward = (PointUnits(box, 0f, 1f) / MapMetrics.UnitsPerCell) - origin;
            return Touches(origin, right, forward, cellX, cellZ);
        }

        // As above with the box's corner and sides (cells) worked out once.
        private static bool Touches(Vector2 origin, Vector2 right, Vector2 forward, int cellX, int cellZ)
        {
            Vector2 offset = new Vector2(cellX, cellZ) - origin;
            return Overlaps(offset, right) && Overlaps(offset, forward);
        }

        /// <summary>Draws <paramref name="box"/> for this frame's camera (the copy of the map nearest the focus).</summary>
        public void Show(in GroundBox box, in CameraFrame frame)
        {
            Vector2 cornerUnits = PointUnits(box, 0f, 0f);
            Vector2 cornerCells = frame.NearestCopy(cornerUnits / MapMetrics.UnitsPerCell);
            Vector2 shift = cornerCells - (cornerUnits / MapMetrics.UnitsPerCell); // whole maps: map cells → drawn cells
            MapGrid grid = _ground.Grid;
            Vector2 right = (PointUnits(box, 1f, 0f) - cornerUnits) / MapMetrics.UnitsPerCell;
            Vector2 forward = (PointUnits(box, 0f, 1f) - cornerUnits) / MapMetrics.UnitsPerCell;
            Vector2 origin = cornerUnits / MapMetrics.UnitsPerCell;
            CellRange(box, out int minX, out int minZ, out int maxX, out int maxZ);
            long range = (long)(maxX - minX + 1) * (maxZ - minZ + 1);
            if (range * GroundOverlayCells.VerticesPerCell > _positions.Length)
            {
                // Only a box beyond the original's limit: grown once, kept for the next drags.
                int cells = (int)Math.Min(range, int.MaxValue / GroundOverlayCells.IndicesPerCell);
                _positions = new Vector3[cells * GroundOverlayCells.VerticesPerCell];
                _triangles = new int[cells * GroundOverlayCells.IndicesPerCell];
                _mesh.indexFormat = _positions.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            }

            int vertex = 0;
            int index = 0;
            for (int z = minZ; z <= maxZ && vertex < _positions.Length; z++)
            {
                for (int x = minX; x <= maxX && vertex < _positions.Length; x++)
                {
                    if (!Touches(origin, right, forward, x, z))
                    {
                        continue;
                    }

                    int first = vertex;
                    for (int j = 0; j <= 1; j++)
                    {
                        for (int i = 0; i <= 1; i++)
                        {
                            float height = GroundOverlayCells.PointUnits(Surface, grid, _scale, x + i, z + j);
                            _positions[vertex++] = new Vector3(x + i + shift.x, height + Lift, z + j + shift.y);
                        }
                    }

                    GroundOverlayCells.Triangles(_triangles, ref index, first, grid.Cells[x, z].IsAntiDiagonal);
                }
            }

            _corners[0] = Drawn(box, 0f, 0f, cornerUnits, cornerCells);
            _corners[1] = Drawn(box, 1f, 0f, cornerUnits, cornerCells);
            _corners[2] = Drawn(box, 0f, 1f, cornerUnits, cornerCells);
            _corners[3] = Drawn(box, 1f, 1f, cornerUnits, cornerCells);

            // The rectangle the floor is cut to, in drawn cells: the corner and the two sides.
            _block.SetVector(BoxOriginId, new Vector4(cornerCells.x, cornerCells.y, 0f, 0f));
            _block.SetVector(BoxAxesId, new Vector4(right.x, right.y, forward.x, forward.y));

            // Per renderer, so two box views sharing the material do not switch each other's lines.
            _block.SetFloat(CellLinesId, _showLines && HasCellLines(box) ? 1f : 0f);
            if (Atlas != null)
            {
                _block.SetTexture(MainTexId, Atlas);
                _block.SetVector(TileRectId, TileRect(WorldModelAtlas.SelectionSlot));
                _block.SetFloat(TiledId, 1f);
            }
            else
            {
                _block.SetFloat(TiledId, 0f);
            }

            _renderer.SetPropertyBlock(_block);
            _mesh.Clear(true);
            _mesh.SetVertices(_positions, 0, vertex);
            _mesh.SetTriangles(_triangles, 0, index, 0, false);
            _mesh.bounds = new Bounds(new Vector3(cornerCells.x, 0f, cornerCells.y), new Vector3(1e4f, 1e4f, 1e4f));
            _object.SetActive(true);
        }

        /// <summary>
        /// The uv rectangle (left, bottom, width, height) of highlight slot <paramref name="slot"/> in the 512 × 1,024 model
        /// atlas, inset by half a texel so bilinear filtering stays inside the tile.
        /// </summary>
        public static Vector4 TileRect(int slot)
        {
            const float width = 512f;
            const float height = 1024f;
            const int size = 32;
            float left = WorldModelAtlas.HighlightLeft + ((slot % WorldModelAtlas.HighlightColumns) * size);
            float top = WorldModelAtlas.HighlightTop + ((slot / WorldModelAtlas.HighlightColumns) * size);
            return new Vector4((left + 0.5f) / width, 1f - ((top + size - 0.5f) / height), (size - 1f) / width, (size - 1f) / height);
        }

        /// <summary>Whether the original draws the cell edges inside <paramref name="box"/>: both sides longer than two cells.</summary>
        public static bool HasCellLines(in GroundBox box) =>
            Math.Abs(box.SideRight) > CellLinesFromUnits && Math.Abs(box.SideForward) > CellLinesFromUnits;

        /// <summary>Stops drawing the box.</summary>
        public void Hide()
        {
            if (_object != null)
            {
                _object.SetActive(false);
            }
        }

        /// <summary>
        /// The box's corners with the smallest and the largest screen x, as drawn this frame (bent with the planet), clamped to
        /// the screen's width. False when the box is hidden or a corner is behind the eye.
        /// </summary>
        public bool TryGetScreenExtremes(in ScreenProjector projector, in CameraFrame frame, out Vector2 left, out Vector2 right)
        {
            left = default;
            right = default;
            if (!IsShown)
            {
                return false;
            }

            for (int i = 0; i < _corners.Length; i++)
            {
                if (!projector.TryProject(frame.Bend(_corners[i]), out Vector2 screen, out _))
                {
                    return false;
                }

                if (i == 0 || screen.x < left.x)
                {
                    left = screen;
                }

                if (i == 0 || screen.x > right.x)
                {
                    right = screen;
                }
            }

            Rect area = projector.PixelRect;
            left.x = Mathf.Clamp(left.x, area.xMin, area.xMax);
            right.x = Mathf.Clamp(right.x, area.xMin, area.xMax);
            return true;
        }

        /// <summary>
        /// The box's upper outline on screen as drawn this frame, left to right, into <paramref name="into"/> (at least 4
        /// points): where the beam lands (<see cref="SelectionBeamView.UpperOutline"/>), x clamped to the screen. Returns
        /// how many points, 0 when the box is hidden or a corner is behind the eye.
        /// </summary>
        public int TryGetScreenOutline(in ScreenProjector projector, in CameraFrame frame, Vector2[] into)
        {
            if (!IsShown)
            {
                return 0;
            }

            Rect area = projector.PixelRect;
            for (int i = 0; i < _corners.Length; i++)
            {
                if (!projector.TryProject(frame.Bend(_corners[i]), out Vector2 screen, out _))
                {
                    return 0;
                }

                screen.x = Mathf.Clamp(screen.x, area.xMin, area.xMax);
                _screenCorners[i] = screen;
            }

            return SelectionBeamView.UpperOutline(_screenCorners, into);
        }

        /// <summary>Destroys the mesh and its object (the material belongs to the caller).</summary>
        public void Dispose()
        {
            DestroyObject(_object);
            DestroyObject(_mesh);
        }

        // A sample in drawn space: cells around the copy of the corner nearest the focus, at the ground's height.
        private Vector3 Drawn(in GroundBox box, float u, float v, Vector2 cornerUnits, Vector2 cornerCells)
        {
            Vector2 units = PointUnits(box, u, v);
            var position = _metrics.Wrap(WorldCoord.FromRaw(Mathf.RoundToInt(units.x * WorldCoord.SubUnitsPerUnit),
                Mathf.RoundToInt(units.y * WorldCoord.SubUnitsPerUnit)));
            Vector2 cells = cornerCells + ((units - cornerUnits) / MapMetrics.UnitsPerCell);
            float height = Surface != null
                ? Surface.SurfaceUnits(new Vector3(units.x / MapMetrics.UnitsPerCell, 0f, units.y / MapMetrics.UnitsPerCell))
                : _scale.HeightToUnits(_ground.HeightAt(position));
            return new Vector3(cells.x, height + Lift, cells.y);
        }

        // Whether a cell square at "offset" (its 00 corner from the box's corner, cells) reaches 0 … 1 along "axis".
        private static bool Overlaps(Vector2 offset, Vector2 axis)
        {
            float length = Vector2.Dot(axis, axis);
            if (length <= 0f)
            {
                return false;
            }

            float a = Vector2.Dot(offset, axis);
            float b = a + axis.x;
            float c = a + axis.y;
            float d = a + axis.x + axis.y;
            float low = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d));
            float high = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
            return high > 0f && low < length;
        }

        private static void DestroyObject(UnityEngine.Object target)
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
