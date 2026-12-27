using System;
using System.Collections.Generic;
using Populous.Presentation.Looks;
using Populous.Presentation.Planet;
using Populous.Presentation.Worlds;
using Populous.Simulation.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Draws a <see cref="MapGrid"/>: one mesh per 16 × 16-cell chunk (<see cref="TerrainChunkLayout"/>), all sharing
    /// one material. <see cref="Refresh"/> rebuilds only the chunks a changed region touches, reusing one pair of
    /// scratch buffers. The world asset supplies the colours: the original's palette-index texture
    /// (<see cref="TerrainTexture"/>), looked up in the world's palette by the shader.
    /// <para>
    /// The map wraps (F3.8): every frame each chunk is drawn, with <see cref="Graphics.RenderMesh"/>, at each copy
    /// <see cref="WrapPlacement"/> finds within the view disc around <see cref="Focus"/>; the shader then keeps only
    /// the cells of the original's disc (<see cref="ViewDisc"/>). World space is fixed: one Unity unit per cell, map
    /// copy 0 at the origin; the component's transform is not used.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // draws after the cameras and controllers that set Focus have moved
    public sealed class TerrainView : MonoBehaviour
    {
        [SerializeField, Tooltip("Material of the terrain (Populous/Terrain shader).")]
        private Material _material;

        [SerializeField, Tooltip("How the terrain is drawn (F3.14); empty = Software 1998, the look of F3.6 – F3.13.")]
        private TerrainLook _look;

        [SerializeField, Min(1), Tooltip("Radius of the drawn disc of cells around the focus (original: 25).")]
        private int _viewRadius = ViewDisc.OriginalRadius;

        [SerializeField, Min(0f), Tooltip("Radius of curvature in cells on a 128 map (original: 45.6); 0 = flat. Scaled by N / 128.")]
        private float _curvatureAt128 = PlanetCurvature.OriginalRadiusAt128;

        private static readonly Unity.Profiling.ProfilerMarker DrawMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Terrain");

        private readonly Vector3[] _vertices = new Vector3[TerrainMeshBuilder.VerticesPerChunk];
        private readonly ushort[] _indices = new ushort[TerrainMeshBuilder.IndicesPerChunk];
        private TerrainChunk[] _chunks = Array.Empty<TerrainChunk>();
        private int[] _touched = Array.Empty<int>();
        private TerrainChunkLayout _layout;
        private TerrainScale _scale = TerrainScale.Original;
        private MapGrid _grid;
        private TerrainTexture _texture;
        private TerrainGpuTables _gpuTables;
        private SeaMaskTexture _seaMask;
        private DestroyedLandChanges _destroyedLand;
        private DynamicLightTexture _dynamicLight;
        private WaterTextureAnimator _water;
        private Texture2D _waterTexture;
        private Texture2D _waveTexture;
        private Texture2D _fadeTexture;
        private bool _animateWater = true;
        private readonly byte[] _waterImage = new byte[WaterTextureAnimator.Side * WaterTextureAnimator.Side];
        private double _waterClock;
        private float _waterFraction;
        private int _waterStep = -1;
        private SeaSwell _swell;
        private Vector2 _focus;
        private Vector2[] _offsets = Array.Empty<Vector2>();

        private static readonly int SeaMaskId = Shader.PropertyToID("_SeaMask");
        private static readonly int DynamicLightId = Shader.PropertyToID("_DynamicLight");
        private static readonly int WaterTextureId = Shader.PropertyToID("_WaterTex");
        private static readonly int WaveTextureId = Shader.PropertyToID("_WaveTex");
        private static readonly int WaterStepId = Shader.PropertyToID("_WaterStep");
        private static readonly int WaterFractionId = Shader.PropertyToID("_WaterFraction");
        private static readonly int UnitsPerHeightId = Shader.PropertyToID("_UnitsPerHeight");

        private static readonly int IndexTextureId = Shader.PropertyToID("_IndexTex");
        private static readonly int PaletteTextureId = Shader.PropertyToID("_PaletteTex");
        private static readonly int MapSideId = Shader.PropertyToID("_MapSide");
        private static readonly int TexelsPerCellId = Shader.PropertyToID("_TexelsPerCell");
        private static readonly int FilterId = Shader.PropertyToID("_Filter");
        private static readonly int TexelSourceId = Shader.PropertyToID("_TexelSource");
        private static readonly int ReliefId = Shader.PropertyToID("_Relief");
        private static readonly int HeightColoursId = Shader.PropertyToID("_HeightColoursTex");
        private static readonly int SlopeColoursId = Shader.PropertyToID("_SlopeColoursTex");
        private static readonly int NoiseId = Shader.PropertyToID("_NoiseTex");
        private static readonly int PointDataId = Shader.PropertyToID("_PointDataTex");
        private static readonly int LightingId = Shader.PropertyToID("_Lighting");
        private static readonly int FadeTextureId = Shader.PropertyToID("_FadeTex");
        private static readonly int FootprintsId = Shader.PropertyToID("_Footprints");
        private static readonly int FootprintAtlasId = Shader.PropertyToID("_FootprintAtlas");
        private static readonly int FootprintTilesId = Shader.PropertyToID("_FootprintTiles");
        private static readonly int UseWorldId = Shader.PropertyToID("_UseWorld");
        private static readonly int PlanetFocusId = Shader.PropertyToID("_PlanetFocus");
        private static readonly int ViewRadiusId = Shader.PropertyToID("_ViewRadius");
        private static readonly int RimCellsId = Shader.PropertyToID("_RimCells");
        private static readonly int PlanetRadiusId = Shader.PropertyToID("_PlanetRadius");

        /// <summary>The bound grid, or null.</summary>
        public MapGrid Grid => _grid;

        /// <summary>The match's destroyed land (scorch, lava): its points take the original's code rows; null = none.</summary>
        public Populous.Simulation.Terrain.IScorchedLandView Scorched { get; set; }

        /// <summary>
        /// The effects' terrain lights per grid point (row-major, 0 … 31; <see cref="Populous.Presentation.Effects.EffectLightField"/>),
        /// added to the land vertices' light; null = none.
        /// </summary>
        public byte[] DynamicLight { get; set; }

        /// <summary>
        /// How the terrain is drawn; null = Software 1998. Read when a grid is bound: set it before
        /// <see cref="Bind"/>, or bind again.
        /// </summary>
        public TerrainLook Look
        {
            get => _look;
            set => _look = value;
        }

        /// <summary>Height scale the meshes are built with.</summary>
        public TerrainScale Scale => _scale;

        /// <summary>The sea swell drawn now (CPU twin of the shader's), or null without a world.</summary>
        public SeaSwell Swell => _swell;

        /// <summary>The water step the shader draws now (0 without a world).</summary>
        public int WaterStep => _waterStep < 0 ? 0 : _waterStep & 0xFFFF;

        /// <summary>The bound world, or null.</summary>
        public WorldAsset World { get; private set; }

        /// <summary>The index texture, or null when no world is bound or the look generates the land on the GPU.</summary>
        public TerrainTexture Texture => _texture;

        /// <summary>The tables of the per-pixel land texture, or null unless the look's source is the GPU (F3.19).</summary>
        public TerrainGpuTables GpuTables => _gpuTables;

        /// <summary>The sea's animated picture (R8 palette indices, 256², 8 × 8 cells, repeating), or null without a world.</summary>
        public Texture2D WaterTexture => _waterTexture;

        /// <summary>The open sea cells (R8, one texel a cell: 255 open sea), or null before <see cref="Bind"/>.</summary>
        public Texture SeaMask => _seaMask?.Texture;

        /// <summary>Number of chunks of the bound grid (0 when unbound).</summary>
        public int ChunkCount => _chunks.Length;

        /// <summary>
        /// Centre of the drawn disc, in cells (the camera's pivot). Set any value: it is wrapped into the first copy of
        /// the map, so callers can keep their camera in one copy by moving it by the same whole map sizes.
        /// </summary>
        public Vector2 Focus
        {
            get => _focus;
            set
            {
                float side = _grid != null ? _grid.Metrics.CellsPerSide : 0f;
                _focus = side > 0f ? new Vector2(Wrap(value.x, side), Wrap(value.y, side)) : value;
            }
        }

        /// <summary>The disc of cells drawn around <see cref="Focus"/>.</summary>
        public ViewDisc ViewDisc
        {
            get => new ViewDisc(Mathf.Max(1, _viewRadius));
            set
            {
                _viewRadius = value.RadiusCells;
                SizeOffsets();
            }
        }

        /// <summary>Width in cells of the disc's outer ring that fades into the sky (0 = the original's hard edge).</summary>
        public int RimCells { get; set; }

        /// <summary>The planet's curvature for the bound map (flat when unbound).</summary>
        public PlanetCurvature Curvature => _grid != null ? new PlanetCurvature(_curvatureAt128, _grid.Metrics) : default;

        /// <summary>Radius of curvature in cells on a 128 map (0 = flat); other sizes scale it by N / 128.</summary>
        public float CurvatureAt128
        {
            get => _curvatureAt128;
            set => _curvatureAt128 = Mathf.Max(0f, value);
        }

        /// <summary>The material every chunk uses.</summary>
        public Material Material
        {
            get => _material;
            set => _material = value;
        }

        /// <summary>Builds every chunk of <paramref name="grid"/>. Replaces any previous binding.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
        public void Bind(MapGrid grid, WorldAsset world)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            Unbind();
            _grid = grid;
            World = world;
            _layout = new TerrainChunkLayout(grid.Metrics);
            _chunks = new TerrainChunk[_layout.ChunkCount];
            _touched = new int[_layout.ChunkCount];
            BindWorld(grid, world);
            for (int i = 0; i < _chunks.Length; i++)
            {
                _chunks[i] = new TerrainChunk(i, _layout.OriginOf(i));
                _chunks[i].Rebuild(grid, _scale, _vertices, _indices);
            }

            SizeOffsets();
            Focus = _focus;
        }

        /// <summary>
        /// The objects' ground shadows the light of the points adds; null for none. Set it after <see cref="Bind"/>, then pass
        /// what <see cref="ObjectShadowMap.TryRebuild"/> changed to <see cref="Refresh"/>.
        /// </summary>
        public ObjectShadowMap ObjectShadows
        {
            get => _objectShadows;
            set
            {
                _objectShadows = value;
                if (_texture != null)
                {
                    _texture.Shading.Objects = value;
                }

                if (_gpuTables != null)
                {
                    _gpuTables.Shading.Objects = value;
                }
            }
        }

        private ObjectShadowMap _objectShadows;

        /// <summary>
        /// The marks people leave on the land; null draws none. They need the world's light table, as every look but the
        /// plainest worlds of the tests has.
        /// </summary>
        public Footprints Footprints
        {
            get => _footprints;
            set
            {
                if (_footprints == value)
                {
                    return;
                }

                _footprints = value;
                _footprintTexture?.Dispose();
                _footprintTexture = value != null ? new FootprintTexture(value.Metrics) : null;
            }
        }

        private Footprints _footprints;
        private FootprintTexture _footprintTexture;

        /// <summary>The mesh of chunk <paramref name="index"/> (for tests and tools).</summary>
        internal Mesh ChunkMesh(int index) => _chunks[index].Mesh;

        /// <summary>
        /// Redraws what depends on the cells in <paramref name="changed"/>: their meshes, light, texture and sea mask.
        /// Pass the region <see cref="TerrainAnalysis.Refresh"/> returns (it already holds every cell whose data or point
        /// height changed, pit fills included); the raw region of <see cref="HeightLayer.TryTakeChanges"/> is too small,
        /// because a changed point also changes the slope and shore of the cells around it. 0 B.
        /// </summary>
        public void Refresh(CellRegion changed)
        {
            if (_grid == null)
            {
                return;
            }

            // A chunk also draws the first row and column of points of the next chunks, so a point is drawn by its own
            // chunk and by the ones before it: widen the region by one backwards.
            CellRegion drawn = new CellRegion(_grid.Metrics.WrapCell(changed.Origin.X - 1, changed.Origin.Z - 1),
                changed.Width + 1, changed.Height + 1, _grid.Metrics);
            _texture?.Refresh(changed);
            _gpuTables?.Refresh(changed);
            _seaMask?.Refresh(changed);
            int count = _layout.ChunksTouching(drawn, _touched);
            for (int i = 0; i < count; i++)
            {
                _chunks[_touched[i]].Rebuild(_grid, _scale, _vertices, _indices);
            }

            Refreshed?.Invoke(changed);
        }

        /// <summary>Raised by <see cref="Refresh"/> with its region (other views of the land, the World View's globe).</summary>
        public event Action<CellRegion> Refreshed;

        /// <summary>
        /// Draws every chunk copy within the view disc around <see cref="Focus"/> for this frame's cameras. 0 B.
        /// Called from <c>LateUpdate</c>, after the camera has moved; tools can call it directly.
        /// </summary>
        public void Draw()
        {
            using var marker = DrawMarker.Auto();
            if (_grid == null || _material == null)
            {
                return;
            }

            if (_destroyedLand != null)
            {
                // Scorch and lava are the points' code byte, drawn by the land texture itself.
                if (_texture != null)
                {
                    _texture.Scorched = Scorched;
                }

                if (_gpuTables != null)
                {
                    _gpuTables.Scorched = Scorched;
                }

                IReadOnlyList<CellRegion> changed = _destroyedLand.Collect(Scorched);
                _texture?.RefreshCodes(changed);
                _gpuTables?.RefreshCodes(changed);
            }

            if (_dynamicLight != null)
            {
                _dynamicLight.Refresh(DynamicLight);
                _material.SetTexture(DynamicLightId, _dynamicLight.Texture);
            }

            DrawFootprints();
            ViewDisc disc = ViewDisc;
            float side = _grid.Metrics.CellsPerSide;
            Shader.SetGlobalVector(PlanetFocusId, new Vector4(_focus.x, 0f, _focus.y, 0f));
            Shader.SetGlobalFloat(ViewRadiusId, disc.RadiusCells);
            Shader.SetGlobalFloat(RimCellsId, RimCells);
            PlanetCurvature curvature = Curvature;
            Shader.SetGlobalFloat(PlanetRadiusId, curvature.RadiusCells);

            // The bend moves vertices along the camera's up axis by up to the drop at the far edge of a visible chunk:
            // grow the culling bounds by that much in every direction.
            float chunkSide = TerrainChunkLayout.CellsPerChunk * TerrainScale.UnitsPerCell;
            float margin = curvature.Drop(disc.RadiusCells + 1 + (chunkSide * 1.5f));

            var renderParams = new RenderParams(_material)
            {
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };

            for (int i = 0; i < _chunks.Length; i++)
            {
                TerrainChunk chunk = _chunks[i];
                var area = new Rect(chunk.Origin.X, chunk.Origin.Z, chunkSide, chunkSide);
                int copies = WrapPlacement.Offsets(_focus, area, side, disc.RadiusCells + 1, _offsets);
                for (int c = 0; c < copies; c++)
                {
                    Vector2 offset = _offsets[c];
                    var position = new Vector3(area.x + offset.x, 0f, area.y + offset.y);
                    Bounds bounds = chunk.Mesh.bounds;
                    bounds.center += position;
                    bounds.Expand(2f * margin);
                    renderParams.worldBounds = bounds;
                    Graphics.RenderMesh(renderParams, chunk.Mesh, 0, Matrix4x4.Translate(position));
                }
            }
        }

        /// <summary>Destroys the chunks.</summary>
        public void Unbind()
        {
            for (int i = 0; i < _chunks.Length; i++)
            {
                _chunks[i].Destroy();
            }

            _chunks = Array.Empty<TerrainChunk>();
            _texture?.Dispose();
            _texture = null;
            _gpuTables?.Dispose();
            _gpuTables = null;
            _seaMask?.Dispose();
            _seaMask = null;
            _destroyedLand = null;
            _dynamicLight?.Dispose();
            _dynamicLight = null;
            DestroyTexture(ref _waterTexture);
            DestroyTexture(ref _waveTexture);
            DestroyTexture(ref _fadeTexture);
            _water = null;
            _swell = null;
            _waterStep = -1;
            _grid = null;
            World = null;
        }

        // The world's colours (F3.6): index texture + palette. Without a world the shader colours by height.
        private void BindWorld(MapGrid grid, WorldAsset world)
        {
            bool hasWorld = world != null && world.Palette != null && world.HeightColours != null && world.SlopeColours != null
                && world.Noise != null && world.WaterNoise != null;
            if (hasWorld)
            {
                WorldTables tables = WorldTables.From(world);
                if (_look != null && _look.TexelSource == TexelSource.GpuPerPixel)
                {
                    _gpuTables = new TerrainGpuTables(grid, tables, TerrainLight.Original);
                }
                else
                {
                    _texture = _look != null
                        ? new TerrainTexture(grid, tables, TerrainLight.Original, Mathf.Min(_look.TexelsPerCell, TerrainLook.MaxCpuTexelsPerCell), _look.Relief)
                        : new TerrainTexture(grid, tables, TerrainLight.Original);
                }
                _seaMask = new SeaMaskTexture(grid);
                _destroyedLand = new DestroyedLandChanges(grid.Metrics);
                _dynamicLight = new DynamicLightTexture(grid.Metrics);
                _water = new WaterTextureAnimator(tables);
                _waterTexture = NewByteTexture("Water", WaterTextureAnimator.Side);
                _waveTexture = NewByteTexture("Waves", WaterTextureAnimator.Side);
                _waveTexture.SetPixelData(tables.WaterNoise.ToArray(), 0);
                _waveTexture.Apply(false, false);
                _swell = new SeaSwell(tables.WaterNoise);
                _animateWater = _look == null || _look.Water == WaterPicture.Animated;
                if (HasFade(world)) // the software light and, in every look, the footprints
                {
                    _fadeTexture = new Texture2D(256, 64, TextureFormat.R8, false, true)
                    {
                        name = "Fade table",
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    _fadeTexture.SetPixelData(world.Fade.bytes, 0);
                    _fadeTexture.Apply(false, true);
                }

                _waterStep = -1;
                AnimateWater(0);
            }

            if (_material == null)
            {
                return;
            }

            _material.SetFloat(UseWorldId, hasWorld ? 1f : 0f);
            _material.SetFloat(MapSideId, grid.Metrics.CellsPerSide);
            _material.SetFloat(UnitsPerHeightId, _scale.UnitsPerHeight);
            if (hasWorld)
            {
                if (_gpuTables != null)
                {
                    _material.SetFloat(TexelSourceId, 1f);
                    _material.SetFloat(TexelsPerCellId, _look.TexelsPerCell);
                    _material.SetTexture(HeightColoursId, _gpuTables.HeightColours);
                    _material.SetTexture(SlopeColoursId, _gpuTables.SlopeColours);
                    _material.SetTexture(NoiseId, _gpuTables.Noise);
                    _material.SetTexture(PointDataId, _gpuTables.PointData);
                }
                else
                {
                    _material.SetFloat(TexelSourceId, 0f);
                    _material.SetTexture(IndexTextureId, _texture.Texture);
                    _material.SetFloat(TexelsPerCellId, _texture.TexelsPerCell);
                }

                _material.SetFloat(ReliefId, _look != null ? (float)_look.Relief : 0f);
                _material.SetFloat(FilterId, _look != null ? (float)_look.Filter : 0f);
                _material.SetFloat(LightingId, (float)Lighting(world));
                if (_fadeTexture != null)
                {
                    _material.SetTexture(FadeTextureId, _fadeTexture);
                }
                _material.SetTexture(PaletteTextureId, world.Palette);
                _material.SetTexture(SeaMaskId, _seaMask.Texture);
                _material.SetTexture(WaterTextureId, _waterTexture);
                _material.SetTexture(WaveTextureId, _waveTexture);
            }
        }

        private void LateUpdate() => Draw();

        private void DrawFootprints()
        {
            bool drawn = _footprintTexture != null && _fadeTexture != null && _footprints.Metrics.CellsPerSide == _grid.Metrics.CellsPerSide;
            _material.SetFloat(FootprintsId, drawn ? 1f : 0f);
            if (drawn)
            {
                _footprintTexture.Refresh(_footprints);
                _material.SetTexture(FootprintAtlasId, _footprintTexture.Atlas);
                _material.SetTexture(FootprintTilesId, _footprintTexture.CellTiles);
            }
        }

        // The look's vertex light, if the world can do it: the fade table needs the world's light table.
        private TerrainLighting Lighting(WorldAsset world)
        {
            TerrainLighting lighting = _look != null ? _look.Lighting : TerrainLighting.None;
            return lighting == TerrainLighting.FadeTable && !HasFade(world) ? TerrainLighting.None : lighting;
        }

        private static bool HasFade(WorldAsset world) => world != null && world.Fade != null && world.Fade.bytes.Length == 256 * 64;

        // A radius edited in the Inspector needs a bigger copy buffer.
        private void OnValidate()
        {
            _viewRadius = Mathf.Max(1, _viewRadius);
            SizeOffsets();
        }

        private void SizeOffsets()
        {
            if (_grid == null)
            {
                return;
            }

            int needed = WrapPlacement.MaxOffsets(TerrainChunkLayout.CellsPerChunk, _grid.Metrics.CellsPerSide, ViewDisc.RadiusCells + 1);
            if (_offsets.Length < needed)
            {
                _offsets = new Vector2[needed];
            }
        }

        private static float Wrap(float value, float side)
        {
            float wrapped = value - (Mathf.Floor(value / side) * side);
            return wrapped >= side ? 0f : wrapped;
        }

        // The sea moves one step per original turn: 12 per second of unscaled real time (plan F4, D11). The original's
        // sea reads the game-turn counter, which keeps counting while paused and ignores the game speed, so the sea
        // never follows the simulation's ticks: it keeps moving in pause and does not race at speed 5.
        private void Update()
        {
            if (_water == null)
            {
                return;
            }

            _waterClock += Time.unscaledDeltaTime;
            SeaMotion motion = _look != null ? _look.SeaMotion : SeaMotion.Smooth;
            SplitWaterClock(_waterClock, motion, out int step, out float fraction);
            AnimateWater(step, fraction);
        }

        /// <summary>
        /// The sea clock (seconds) as a whole step at 12 per second and the fraction towards the next one (plan F4.11).
        /// The step is the same in both motions; <see cref="SeaMotion.Stepped"/> forces the fraction to 0.
        /// </summary>
        internal static void SplitWaterClock(double seconds, SeaMotion motion, out int step, out float fraction)
        {
            double steps = seconds * WaterTextureAnimator.StepsPerSecond;
            double whole = System.Math.Floor(steps);
            step = unchecked((int)(long)whole);
            fraction = motion == SeaMotion.Smooth ? (float)(steps - whole) : 0f;
        }

        /// <summary>The fraction towards the next water step the swell is drawn at (0 in the stepped motion).</summary>
        public float WaterFraction => _waterFraction;

        /// <summary>Moves the sea to water step <paramref name="step"/> plus <paramref name="fraction"/> of the next (every frame).</summary>
        internal void AnimateWater(int step, float fraction)
        {
            AnimateWater(step);
            _waterFraction = fraction;
            if (_material != null)
            {
                _material.SetFloat(WaterFractionId, fraction);
            }
        }

        /// <summary>How many times the water picture was generated (tests: not once per frame).</summary>
        internal int WaterPictureVersion { get; private set; }

        /// <summary>The water picture as last generated (tests).</summary>
        internal ReadOnlySpan<byte> WaterImage => _waterImage;

        /// <summary>Moves the sea to water step <paramref name="step"/> (called every frame; tests call it directly).</summary>
        internal void AnimateWater(int step)
        {
            if (step == _waterStep)
            {
                return;
            }

            // The swell always moves; the water picture is drawn once, at step 0, when the level loads (both looks, as the
            // 1.5). Only a look set to Animated (the 1998 routine) scrolls it.
            bool first = _waterStep < 0;
            _waterStep = step;
            if (_animateWater || first)
            {
                _water.Generate(_animateWater ? step : 0, _waterImage);
                WaterPictureVersion++;
                _waterTexture.SetPixelData(_waterImage, 0);
                _waterTexture.Apply(false, false);
            }

            if (_material != null)
            {
                _material.SetInteger(WaterStepId, step & 0xFFFF);
            }
        }

        private static Texture2D NewByteTexture(string name, int side) => new Texture2D(side, side, TextureFormat.R8, false, true)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
        };

        private static void DestroyTexture(ref Texture2D texture)
        {
            if (texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(texture);
            }
            else
            {
                DestroyImmediate(texture);
            }

            texture = null;
        }

        private void OnDestroy()
        {
            Footprints = null;
            Unbind();
        }
    }
}
