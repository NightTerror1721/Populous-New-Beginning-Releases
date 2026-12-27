using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Looks
{
    /// <summary>
    /// How the planet is drawn (plan F3.14): texel density and filtering of the terrain texture, the relief
    /// rule, the vertex light, the sea picture and the sky. Data, so the faithful looks (Classic = the hardware
    /// renderer, Software 1998) and later a modern one are assets, not code paths; the simulation, the mesh, the
    /// camera and picking never depend on it. A new instance has the Classic values.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/Terrain look", fileName = "TerrainLook")]
    public sealed class TerrainLook : ScriptableObject
    {
        /// <summary>Texel densities a look can ask for.</summary>
        public static readonly int[] SupportedTexelsPerCell = { 8, 16, 32, 64, 128, 256 };

        /// <summary>Largest density of <see cref="TexelSource.CpuImage"/>.</summary>
        public const int MaxCpuTexelsPerCell = 64;

        [SerializeField, Tooltip("Texels per cell side: 8 (software), 16 (hardware), 32 (hardware hires), 64 – 256 (1.5 terrain detail; 128 and 256 need the GPU source).")]
        private int _texelsPerCell = 256;

        [SerializeField, Tooltip("Image of the whole map on the CPU (8 – 64) or generated per pixel on the GPU (any density).")]
        private TexelSource _texelSource = TexelSource.GpuPerPixel;

        [SerializeField, Tooltip("Point (software), bilinear clamped inside each cell (hardware tiles) or bilinear across cells (smooth, the default).")]
        private TerrainFilter _filter = TerrainFilter.Bilinear;

        [SerializeField, Tooltip("Relief rule of the light column.")]
        private TerrainRelief _relief = TerrainRelief.DiagonalBump;

        [SerializeField, Tooltip("How the per-vertex light value changes the colour.")]
        private TerrainLighting _lighting = TerrainLighting.DiffuseSpecular;

        [SerializeField, Tooltip("Picture of the open-sea cells.")]
        private WaterPicture _water = WaterPicture.StaticAtLoad;

        [SerializeField, Tooltip("Swell of the sea: whole steps as the original (Stepped) or blended between steps every frame (Smooth). Same pace either way.")]
        private SeaMotion _seaMotion = SeaMotion.Smooth;

        [SerializeField, Tooltip("Palette sky or the three true-colour layers.")]
        private SkyStyle _sky = SkyStyle.Layers;

        [SerializeField, Tooltip("The preset's disc (the original) or up to the horizon with a soft rim.")]
        private DrawnArea _drawnArea = DrawnArea.Horizon;

        [SerializeField, Tooltip("How the black fog of war is drawn (plan F13.12).")]
        private FogLook _fog = new FogLook();

        /// <summary>Texels per cell side.</summary>
        public int TexelsPerCell => _texelsPerCell;

        /// <summary>Where the land texture's indices come from.</summary>
        public TexelSource TexelSource => _texelSource;

        /// <summary>How the terrain texture is sampled (the CPU image; the GPU source computes every pixel).</summary>
        public TerrainFilter Filter => _filter;

        /// <summary>Relief rule of the light column.</summary>
        public TerrainRelief Relief => _relief;

        /// <summary>How the vertex light changes the colour.</summary>
        public TerrainLighting Lighting => _lighting;

        /// <summary>Picture of the open-sea cells.</summary>
        public WaterPicture Water => _water;

        /// <summary>How the sea's swell moves between whole steps.</summary>
        public SeaMotion SeaMotion => _seaMotion;

        /// <summary>How the sky is drawn.</summary>
        public SkyStyle Sky => _sky;

        /// <summary>How far the planet is drawn around the focus.</summary>
        public DrawnArea DrawnArea => _drawnArea;

        /// <summary>How the black fog of war is drawn.</summary>
        public FogLook Fog => _fog ??= new FogLook();

        /// <summary>The hardware renderer's look (the default), as a new instance.</summary>
        public static TerrainLook CreateClassic()
        {
            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = "Classic";
            return look;
        }

        /// <summary>The software renderer's look (what F3.6 – F3.13 drew), as a new instance.</summary>
        public static TerrainLook CreateSoftware1998()
        {
            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = "Software 1998";
            look.Set(8, TerrainFilter.Point, TerrainRelief.SoftwareDisp, TerrainLighting.FadeTable,
                WaterPicture.StaticAtLoad, SkyStyle.Palette); // the 1.5 builds the water picture once, in both renderers
            look._drawnArea = DrawnArea.PresetDisc;
            look._seaMotion = SeaMotion.Stepped;
            look._fog = FogLook.CreateSoftware1998();
            return look;
        }

        /// <summary>A new instance with this look's settings and another texture density (an options screen's choice).</summary>
        /// <exception cref="System.ArgumentOutOfRangeException">Not one of <see cref="SupportedTexelsPerCell"/>.</exception>
        public TerrainLook WithTexelsPerCell(int texelsPerCell)
        {
            if (System.Array.IndexOf(SupportedTexelsPerCell, texelsPerCell) < 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(texelsPerCell), texelsPerCell, "8, 16, 32 or 64");
            }

            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = name;
            TexelSource source = texelsPerCell > MaxCpuTexelsPerCell ? TexelSource.GpuPerPixel : _texelSource;
            look.Set(texelsPerCell, _filter, _relief, _lighting, _water, _sky, source);
            look._drawnArea = _drawnArea;
            look._fog = Fog.Clone();
            look._seaMotion = _seaMotion;
            return look;
        }

        /// <summary>A new instance with this look's settings and another filter.</summary>
        public TerrainLook WithFilter(TerrainFilter filter)
        {
            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = name;
            look.Set(_texelsPerCell, filter, _relief, _lighting, _water, _sky, _texelSource);
            look._drawnArea = _drawnArea;
            look._fog = Fog.Clone();
            look._seaMotion = _seaMotion;
            return look;
        }

        /// <summary>
        /// A new instance with this look's settings and another texel source; the CPU image keeps at most
        /// <see cref="MaxCpuTexelsPerCell"/>.
        /// </summary>
        public TerrainLook WithTexelSource(TexelSource source)
        {
            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = name;
            int texels = source == TexelSource.CpuImage ? Mathf.Min(_texelsPerCell, MaxCpuTexelsPerCell) : _texelsPerCell;
            look.Set(texels, _filter, _relief, _lighting, _water, _sky, source);
            look._drawnArea = _drawnArea;
            look._fog = Fog.Clone();
            look._seaMotion = _seaMotion;
            return look;
        }

        /// <summary>Adds a line to <paramref name="problems"/> for every inconsistent setting.</summary>
        public void Validate(List<string> problems)
        {
            if (System.Array.IndexOf(SupportedTexelsPerCell, _texelsPerCell) < 0)
            {
                problems.Add(name + ": texels per cell must be 8, 16, 32, 64, 128 or 256 (is " + _texelsPerCell + ")");
            }

            if (_texelSource == TexelSource.CpuImage && _texelsPerCell > MaxCpuTexelsPerCell)
            {
                problems.Add(name + ": the CPU image goes up to " + MaxCpuTexelsPerCell + " texels per cell; use the GPU source");
            }
        }

        /// <summary>A new instance with this look's settings and another sea motion.</summary>
        public TerrainLook WithSeaMotion(SeaMotion motion)
        {
            TerrainLook look = CreateInstance<TerrainLook>();
            look.name = name;
            look.Set(_texelsPerCell, _filter, _relief, _lighting, _water, _sky, _texelSource);
            look._drawnArea = _drawnArea;
            look._fog = Fog.Clone();
            look._seaMotion = motion;
            return look;
        }

        /// <summary>Sets every field (tests and tools; assets are edited in the inspector).</summary>
        internal void Set(int texelsPerCell, TerrainFilter filter, TerrainRelief relief,
            TerrainLighting lighting, WaterPicture water, SkyStyle sky, TexelSource source = TexelSource.CpuImage)
        {
            _texelSource = source;
            _texelsPerCell = texelsPerCell;
            _filter = filter;
            _relief = relief;
            _lighting = lighting;
            _water = water;
            _sky = sky;
        }
    }
}
