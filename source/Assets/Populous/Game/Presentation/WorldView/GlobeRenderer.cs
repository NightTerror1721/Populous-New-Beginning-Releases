using System;
using Populous.Assets;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// Draws the World View with the 3D view's camera in about four calls (space and stars, the planet, the air and sun, the markers;
    /// WorldView*.shader), each placing itself in pixels just behind the near plane on <see cref="Layer"/>. 0 B a frame.
    /// </summary>
    public sealed class GlobeRenderer : IDisposable
    {
        /// <summary>The layer drawn on (otherwise unused): the camera can show the globe alone.</summary>
        public const int Layer = 31;

        /// <summary>Rings of the planet mesh from the front to the rim.</summary>
        public const int Rings = 96;

        /// <summary>Segments of the planet mesh round.</summary>
        public const int Segments = 128;

        /// <summary>The original's stars.</summary>
        public const int StarCount = 1000;

        /// <summary>The stars' seed.</summary>
        public const uint StarSeed = 123456789u;

        private static readonly int CentreId = Shader.PropertyToID("_WVCentre");
        private static readonly int GlobeId = Shader.PropertyToID("_WVGlobe");
        private static readonly int ViewportId = Shader.PropertyToID("_WVViewport");
        private static readonly int FadeId = Shader.PropertyToID("_WVFade");
        private static readonly int SunId = Shader.PropertyToID("_WVSun");
        private static readonly int HeightsId = Shader.PropertyToID("_WVHeights");
        private static readonly int GroundId = Shader.PropertyToID("_Ground");
        private static readonly int GroundTexelsId = Shader.PropertyToID("_GroundTexels");
        private static readonly int PaletteId = Shader.PropertyToID("_Palette");
        private static readonly int WaterId = Shader.PropertyToID("_WaterTex");
        private static readonly int CloudsId = Shader.PropertyToID("_Clouds");
        private static readonly int CloudAmountId = Shader.PropertyToID("_CloudAmount");
        private static readonly int HoverId = Shader.PropertyToID("_Hover");
        private static readonly int HoverColourId = Shader.PropertyToID("_HoverColour");
        private static readonly int CircleCountId = Shader.PropertyToID("_CircleCount");
        private static readonly int CirclesId = Shader.PropertyToID("_Circles");
        private static readonly int CircleColoursId = Shader.PropertyToID("_CircleColours");
        private static readonly int StarShiftId = Shader.PropertyToID("_StarShift");
        private static readonly int MarkersId = Shader.PropertyToID("_Markers");
        private static readonly int MarkerColoursId = Shader.PropertyToID("_MarkerColours");
        private static readonly int StageId = Shader.PropertyToID("_WVStage");
        private static readonly int IconsId = Shader.PropertyToID("_Icons");
        private static readonly int IconSizesId = Shader.PropertyToID("_IconSizes");
        private static readonly int HasIconsId = Shader.PropertyToID("_HasIcons");
        private static readonly int FootprintId = Shader.PropertyToID("_Footprint");
        private static readonly int FootColoursId = Shader.PropertyToID("_FootColours");
        private static readonly int SeaMaskId = Shader.PropertyToID("_SeaMask");
        private static readonly int MapGroundId = Shader.PropertyToID("_MapGround");

        /// <summary>Icons the markers' shader holds sizes for.</summary>
        public const int MaxIcons = 64;

        /// <summary>The relief: share of the radius per height unit (the original's 1,024 = 15 %, exaggerated to read at this scale).</summary>
        public const float ReliefPerHeight = 0.15f / 1024f;

        // Towards the sun, view space: upper left, in front.
        private static readonly Vector4 Sun = new Vector4(-0.55f, 0.6f, 0.58f, 0f);

        private readonly Material _globe;
        private readonly Material _space;
        private readonly Material _air;
        private readonly Material _markers;
        private readonly Mesh _globeMesh;
        private readonly Mesh _spaceMesh;
        private readonly Mesh _quad;
        private readonly Vector4[] _circles = new Vector4[GlobeMarkerSource.MaxCircles];
        private readonly Vector4[] _circleColours = new Vector4[GlobeMarkerSource.MaxCircles];
        private int _circleCount;
        private readonly Vector4[] _colours = new Vector4[GlobeMarker.Colours];
        private ComputeBuffer _buffer;
        private int _markerCount;
        private GlobeSurface _surface;
        private bool _groundLit;
        private readonly Texture2DArray _icons;        // smoothed (modern), else the original pixels
        private readonly Texture2DArray _classicIcons;
        private readonly Vector4[] _iconSizes = new Vector4[MaxIcons];
        private readonly Vector4[] _classicSizes = new Vector4[MaxIcons];
        private Texture2DArray _activeIcons;
        private Vector4[] _activeSizes;
        private int _iconSet = -1;
        private Texture2D _footprint;

        private GlobeRenderer(Material globe, Material space, Material air, Material markers, IGameSprites sprites)
        {
            _globe = globe;
            _space = space;
            _air = air;
            _markers = markers;
            _globeMesh = BuildGlobeMesh(Rings, Segments);
            _spaceMesh = BuildSpaceMesh(StarCount, StarSeed);
            _quad = BuildQuad();
            _colours[GlobeMarker.WildColour] = Shaded(GlobeMarker.Wild);
            _colours[GlobeMarker.TreeColour] = Shaded(GlobeMarker.Tree);
            _colours[GlobeMarker.NeutralColour] = Shaded(GlobeMarker.Neutral);
            _icons = GlobeIcons.Load(sprites, true, out Vector4[] sizes);
            Array.Copy(sizes, _iconSizes, Mathf.Min(sizes.Length, MaxIcons));
            _classicIcons = GlobeIcons.Load(sprites, false, out sizes);
            Array.Copy(sizes, _classicSizes, Mathf.Min(sizes.Length, MaxIcons));
            UseIcons(true);
        }

        // The modern globe's smooth icons, the classic one's original pixels (either set stands in for a missing other).
        private void UseIcons(bool smooth)
        {
            int set = smooth ? 1 : 0;
            if (set == _iconSet)
            {
                return;
            }

            _iconSet = set;
            bool useSmooth = smooth ? _icons != null : _classicIcons == null && _icons != null;
            _activeIcons = useSmooth ? _icons : _classicIcons;
            _activeSizes = useSmooth ? _iconSizes : _classicSizes;
        }

        // The state set once (colours, icons, circles, the markers' buffer) is written again before every draw: Unity can drop a runtime
        // material's values for properties its shader does not list (arrays, plain floats) after the material was made, and the
        // globe then drew every marker and building cell without its tribe's colour and the icons as plain squares.
        private void ApplyState()
        {
            _markers.SetVectorArray(MarkerColoursId, _colours);
            _globe.SetVectorArray(FootColoursId, _colours);
            _globe.SetInt(CircleCountId, _circleCount);
            _globe.SetVectorArray(CirclesId, _circles);
            _globe.SetVectorArray(CircleColoursId, _circleColours);
            _markers.SetVectorArray(IconSizesId, _activeSizes);
            _markers.SetFloat(HasIconsId, _activeIcons != null ? 1f : 0f);
            if (_activeIcons != null)
            {
                _markers.SetTexture(IconsId, _activeIcons);
            }

            if (_buffer != null)
            {
                _markers.SetBuffer(MarkersId, _buffer);
            }
        }

        /// <summary>A renderer with the icons of <paramref name="sprites"/>, or null (with a warning) when a shader is missing.</summary>
        public static GlobeRenderer Create(IGameSprites sprites)
        {
            Shader globe = Shader.Find("Populous/WorldViewGlobe"), space = Shader.Find("Populous/WorldViewSpace");
            Shader air = Shader.Find("Populous/WorldViewAtmosphere"), markers = Shader.Find("Populous/WorldViewMarkers");
            if (globe == null || space == null || air == null || markers == null)
            {
                Debug.LogWarning("[WorldView] a World View shader is missing");
                return null;
            }

            return new GlobeRenderer(NewMaterial(globe), NewMaterial(space), NewMaterial(air), NewMaterial(markers), sprites);
        }

        /// <summary>The planet mesh's vertex count.</summary>
        public int GlobeVertices => _globeMesh.vertexCount;

        /// <summary>
        /// Draws <paramref name="surface"/> with the 3D view's sea picture <paramref name="water"/> and open sea cells
        /// <paramref name="seaMask"/> (the coast as the map shows it).
        /// </summary>
        public void Bind(GlobeSurface surface, Texture water, Texture seaMask)
        {
            _surface = surface;
            _globe.SetTexture(PaletteId, surface.Palette);
            _globe.SetTexture(WaterId, water != null ? water : Texture2D.blackTexture);
            _globe.SetTexture(CloudsId, surface.Clouds);
            _groundLit = false;
            _globe.SetTexture(GroundId, null);
            _globe.SetTexture(MapGroundId, surface.Ground(true));
            _globe.SetTexture(SeaMaskId, seaMask != null ? seaMask : Texture2D.blackTexture);
            int side = surface.Side;
            if (_footprint == null || _footprint.width != side)
            {
                DestroyObject(_footprint);
                _footprint = new Texture2D(side, side, TextureFormat.R8, false, true)
                {
                    name = "World View footprints",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat,
                    hideFlags = HideFlags.DontSave,
                };
                SetFootprint(new byte[side * side]); // no footprints until the first gather
            }

            _globe.SetTexture(FootprintId, _footprint);
        }

        /// <summary>The buildings' body cells: one byte a cell, 0 none or 1 + a colour index (<see cref="GlobeMarkerSource.Footprint"/>).; false when not uploaded (no texture or another map size).</summary>
        public bool SetFootprint(ReadOnlySpan<byte> cells)
        {
            if (_footprint == null)
            {
                return false;
            }

            NativeArray<byte> pixels = _footprint.GetPixelData<byte>(0);
            if (pixels.Length != cells.Length)
            {
                return false;
            }

            cells.CopyTo(pixels.AsSpan());
            _footprint.Apply(false, false);
            return true;
        }

        /// <summary>The tribes' colours (index = tribe index), as they should show (sRGB).</summary>
        public void SetTribeColours(ReadOnlySpan<Color32> colours)
        {
            for (int i = 0; i < GlobeMarker.TribeColours; i++)
            {
                _colours[i] = Shaded(i < colours.Length ? (Color)colours[i] : Color.white);
            }
        }

        /// <summary>
        /// <paramref name="c"/> (sRGB) as the shaders' colour arrays take it: linear in a linear project, as
        /// <see cref="Material.SetColor(int, Color)"/> converts (vector arrays are not converted).
        /// </summary>
        public static Vector4 Shaded(Color c)
        {
            Color shaded = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
            return new Vector4(shaded.r, shaded.g, shaded.b, 1f);
        }

        /// <summary>Uploads the first <paramref name="count"/> markers.</summary>
        public void SetMarkers(NativeArray<GlobeMarker> markers, int count)
        {
            if (_buffer == null || _buffer.count < count)
            {
                _buffer?.Release();
                _buffer = new ComputeBuffer(Mathf.Max(1024, Mathf.NextPowerOfTwo(Mathf.Max(1, count))), GlobeMarker.Stride, ComputeBufferType.Structured);
            }

            if (count > 0)
            {
                _buffer.SetData(markers, 0, 0, count);
            }

            _markerCount = count;
        }

        /// <summary>The surface circles.</summary>
        public void SetCircles(ReadOnlySpan<GlobeCircle> circles)
        {
            int n = Mathf.Min(circles.Length, _circles.Length);
            for (int i = 0; i < n; i++)
            {
                GlobeCircle c = circles[i];
                _circles[i] = new Vector4(c.Centre.x, c.Centre.y, c.Radius, (float)c.Style);
                _circleColours[i] = c.Colour >= 0 && c.Colour < _colours.Length ? _colours[c.Colour] : new Vector4(1f, 1f, 1f, 1f);
            }

            _circleCount = n; // sent by ApplyState, before every draw
        }

        /// <summary>
        /// Where space starts over the 3D view, pixels from the globe's centre (x), and half the width of its soft edge (y): the
        /// 3D map's disc while the globe is flat (the two pictures are the same), closing onto the globe mesh's own outline as
        /// the globe fades in over it: from the first moment it bends (and shrinks), the flat map behind never shows round it.
        /// </summary>
        public static Vector2 SpaceEdge(in GlobeDrawState s, float halfCells)
        {
            float cells = Mathf.Min(s.DiscCells, halfCells); // the mesh ends at the sphere's rim
            float outline = Mathf.Lerp(cells * s.FlatPixelsPerCell, s.Radius * Mathf.Sin(GlobeProjection.AngleOf(cells, halfCells)), s.Bend);
            float closed = s.Bend > 0f ? 1f : Mathf.Clamp01(s.GlobeAlpha);
            float disc = Mathf.Max(s.DiscCells * s.FlatPixelsPerCell, outline);
            float rim = Mathf.Lerp(disc, outline, closed);
            float soft = Mathf.Lerp(rim * 0.1f, 1f, closed);
            return new Vector2(rim - (2f * soft * closed), soft); // closed: the soft edge ends at the outline, under the globe
        }

        /// <summary>Draws one frame for <paramref name="camera"/>.</summary>
        public void Draw(Camera camera, in GlobeDrawState s)
        {
            if (camera == null || _surface == null)
            {
                return;
            }

            if (_globe.GetTexture(GroundId) == null || _groundLit != !s.Lit)
            {
                _groundLit = !s.Lit;
                _globe.SetTexture(GroundId, _surface.Ground(_groundLit));
                _globe.SetFloat(GroundTexelsId, _surface.GroundTexelsPerCell);
            }

            float halfCells = GlobeProjection.HalfCells(s.Side);
            UseIcons(s.Lit);
            ApplyState();
            float relief = s.Lit ? ReliefPerHeight : 0f;
            Shader.SetGlobalVector(CentreId, new Vector4(s.Centre.x, s.Centre.y, s.Side, halfCells));
            Shader.SetGlobalVector(GlobeId, new Vector4(s.Radius, s.Bend, s.FlatPixelsPerCell, s.DiscCells));
            Shader.SetGlobalVector(ViewportId, new Vector4(camera.pixelWidth, camera.pixelHeight, relief, s.Lit ? 1f : 0f));
            Shader.SetGlobalVector(FadeId, new Vector4(s.GlobeAlpha, s.Space, s.Effects, s.Time));
            Shader.SetGlobalVector(SunId, new Vector4(Sun.x, Sun.y, Sun.z, s.MarkerScale));
            Shader.SetGlobalTexture(HeightsId, _surface.Heights);
            // The globe's outline on screen (flat disc → sphere): space covers the 3D view only outside it, so the map and the
            // globe crossfade inside without a dark frame between them.
            Vector2 edge = SpaceEdge(s, halfCells);
            Shader.SetGlobalVector(StageId, new Vector4(s.SpaceBehind ? 1f : 0f, 1f - s.Bend, edge.x, edge.y));
            _globe.SetFloat(CloudAmountId, s.Lit ? s.Clouds : 0f);
            _globe.SetVector(HoverId, new Vector4(s.Hover.x, s.Hover.y, s.Hover.x >= 0 ? 1f : 0f, 0f));
            _globe.SetColor(HoverColourId, s.HoverColour);
            _space.SetVector(StarShiftId, s.StarShift);

            Transform eye = camera.transform;
            var rp = new RenderParams(_space) // the constructor's defaults (rendering layer mask and the rest) let URP draw it
            {
                layer = Layer,
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(eye.position + (eye.forward * (camera.nearClipPlane + 1f)), Vector3.one),
            };

            if (s.Space > 0f || s.Effects > 0f)
            {
                rp.material = _space;
                Graphics.RenderMesh(rp, _spaceMesh, 0, Matrix4x4.identity);
            }

            if (s.GlobeAlpha > 0f)
            {
                rp.material = _globe;
                Graphics.RenderMesh(rp, _globeMesh, 0, Matrix4x4.identity);
            }

            if (s.Lit && s.Effects > 0f)
            {
                rp.material = _air;
                Graphics.RenderMesh(rp, _quad, 0, Matrix4x4.identity);
            }

            if (s.Effects > 0f && _markerCount > 0 && _buffer != null)
            {
                rp.material = _markers;
                Graphics.RenderPrimitives(rp, MeshTopology.Triangles, _markerCount * 6, 1);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _buffer?.Release();
            _buffer = null;
            DestroyObject(_globe);
            DestroyObject(_space);
            DestroyObject(_air);
            DestroyObject(_markers);
            DestroyObject(_globeMesh);
            DestroyObject(_spaceMesh);
            DestroyObject(_quad);
            DestroyObject(_icons);
            DestroyObject(_classicIcons);
            DestroyObject(_footprint);
        }

        /// <summary>The polar mesh: x = 0 … 1 from the front to the rim, y = the angle round (radians).</summary>
        public static Mesh BuildGlobeMesh(int rings, int segments)
        {
            var vertices = new Vector3[(rings + 1) * (segments + 1)];
            for (int r = 0; r <= rings; r++)
            {
                for (int s = 0; s <= segments; s++)
                {
                    vertices[(r * (segments + 1)) + s] = new Vector3(r / (float)rings, s * 2f * Mathf.PI / segments, 0f);
                }
            }

            var triangles = new int[rings * segments * 6];
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = (r * (segments + 1)) + s, b = a + 1, c = a + segments + 1, d = c + 1;
                    triangles[t++] = a;
                    triangles[t++] = c;
                    triangles[t++] = d;
                    triangles[t++] = a;
                    triangles[t++] = d;
                    triangles[t++] = b;
                }
            }

            var mesh = new Mesh { name = "World View planet", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }

        /// <summary>The black quad then <paramref name="count"/> stars (2 × 2 or 3 × 3 pixels, 16 layers, 8 shades).</summary>
        public static Mesh BuildSpaceMesh(int count, uint seed)
        {
            var vertices = new Vector3[4 * (count + 1)];
            var stars = new Vector4[vertices.Length];
            var indices = new int[6 * (count + 1)];
            uint state = seed;
            for (int i = 0; i <= count; i++)
            {
                int v = i * 4;
                if (i == 0)
                {
                    vertices[0] = new Vector3(0f, 0f, 0f);
                    vertices[1] = new Vector3(1f, 0f, 0f);
                    vertices[2] = new Vector3(1f, 1f, 0f);
                    vertices[3] = new Vector3(0f, 1f, 0f);
                }
                else
                {
                    float x = Next(ref state), y = Next(ref state);
                    float layer = Mathf.Floor(Next(ref state) * 16f);
                    float shade = (1f + Mathf.Floor(Next(ref state) * 8f)) / 8f;
                    float size = Next(ref state) < 0.12f ? 1.5f : 1f;
                    for (int k = 0; k < 4; k++)
                    {
                        vertices[v + k] = new Vector3(x, y, 1f);
                        float cx = k == 1 || k == 2 ? size : -size, cy = k >= 2 ? size : -size;
                        stars[v + k] = new Vector4(cx, cy, layer, shade);
                    }
                }

                int t = i * 6;
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = "World View space", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, stars);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "World View air", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 0f), new Vector3(0f, 1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }

        // The stars' generator: a 32-bit LCG, 0 … 1.
        private static float Next(ref uint state)
        {
            state = (state * 1664525u) + 1013904223u;
            return (state >> 8) / 16777216f;
        }

        private static Material NewMaterial(Shader shader) => new Material(shader) { name = shader.name, hideFlags = HideFlags.DontSave };

        private static void DestroyObject(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }
    }
}
