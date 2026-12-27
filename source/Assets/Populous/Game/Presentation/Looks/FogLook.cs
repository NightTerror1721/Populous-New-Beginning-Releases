using System;
using UnityEngine;

namespace Populous.Presentation.Looks
{
    /// <summary>
    /// How the black fog of war is drawn (almost black, truly volumetric, flattened): unexplored land sinks to
    /// <see cref="FloorHeight"/> and is blackened, and a body of animated 3D noise fills it up to a billowing top at
    /// <see cref="TopHeight"/>, ray-marched per pixel by a screen pass (<c>FogVolumePass</c>). Exploring thins it over
    /// <see cref="FadeSeconds"/>. Part of <see cref="TerrainLook"/>; a new instance has the Classic values.
    /// </summary>
    [Serializable]
    public sealed class FogLook
    {
        [SerializeField, Range(0, 1024), Tooltip("Floor the unexplored land is flattened to, terrain height units (hides the relief).")]
        private int _floorHeight = 64;

        [SerializeField, Range(64, 2048), Tooltip("Top of the fog, terrain height units (the highest ground is 1024).")]
        private int _topHeight = 900;

        [SerializeField, Range(0.1f, 20f), Tooltip("Density of the fog, per cell of path (higher = more opaque).")]
        private float _density = 6f;

        [SerializeField, Range(8, 128), Tooltip("Samples a pixel's ray takes through the fog.")]
        private int _steps = 48;

        [SerializeField, Tooltip("March the fog at half the screen's resolution (about a quarter of the cost) and blend it up.")]
        private bool _halfResolution;

        [SerializeField, Range(16, 1024), Tooltip("Fog over the land sloping down from the edge, terrain height units (thin, so it hides no explored land behind).")]
        private int _slopeLayer = 200;

        [SerializeField, Range(4f, 80f), Tooltip("Longest stretch of a ray marched, cells (also how far the fog shows against the sky).")]
        private float _maxRayCells = 40f;

        [SerializeField, Range(0f, 1f), Tooltip("What is left of the colour of the ground under the fog (0 = black).")]
        private float _groundLeft = 0f;

        [SerializeField, Tooltip("Dark tone of the fog.")]
        private Color _cloudDark = new Color(0.002f, 0.0022f, 0.003f, 1f);

        [SerializeField, Tooltip("Light tone of the fog (its top and wisps).")]
        private Color _cloudLight = new Color(0.022f, 0.024f, 0.031f, 1f);

        [SerializeField, Min(0.5f), Tooltip("Size of the fog's billows, cells.")]
        private float _cloudScale = 2.2f;

        [SerializeField, Min(0f), Tooltip("Drift of the fog, cells per second.")]
        private float _cloudSpeed = 0.12f;

        [SerializeField, Range(0f, 2f), Tooltip("How far the noise moves the fog's edge, cells.")]
        private float _edgeNoise = 0.6f;

        [SerializeField, Range(0.01f, 0.5f), Tooltip("Width of the edge's blend, share of a cell (small = hard edge).")]
        private float _edgeSoftness = 0.3f;

        [SerializeField, Range(0f, 5f), Tooltip("Seconds the fog takes to clear over newly explored land.")]
        private float _fadeSeconds = 0.6f;

        [SerializeField, Range(0f, 1f), Tooltip("Colour lost by the land out of sight (the grey fog; 1 = fully grey).")]
        private float _greyDesaturate = 0.65f;

        [SerializeField, Range(0f, 1f), Tooltip("What is left of the light of the land out of sight (the grey fog).")]
        private float _greyLight = 0.3f;

        /// <summary>Colour lost out of sight, 0 … 1.</summary>
        public float GreyDesaturate => _greyDesaturate;

        /// <summary>Light left out of sight, 0 … 1.</summary>
        public float GreyLight => _greyLight;

        /// <summary>Fog over the slope at the edge, terrain height units.</summary>
        public int SlopeLayer => _slopeLayer;

        /// <summary>The fog is marched at half the screen's resolution.</summary>
        public bool HalfResolution => _halfResolution;

        /// <summary>Floor of the unexplored land, terrain height units.</summary>
        public int FloorHeight => _floorHeight;

        /// <summary>Top of the fog, terrain height units.</summary>
        public int TopHeight => _topHeight;

        /// <summary>Density per cell of path.</summary>
        public float Density => _density;

        /// <summary>Samples per ray.</summary>
        public int Steps => _steps;

        /// <summary>Longest stretch of a ray marched, cells.</summary>
        public float MaxRayCells => _maxRayCells;

        /// <summary>What is left of the ground's colour under the fog.</summary>
        public float GroundLeft => _groundLeft;

        /// <summary>Dark tone.</summary>
        public Color CloudDark => _cloudDark;

        /// <summary>Light tone.</summary>
        public Color CloudLight => _cloudLight;

        /// <summary>Size of the billows, cells.</summary>
        public float CloudScale => _cloudScale;

        /// <summary>Drift, cells per second.</summary>
        public float CloudSpeed => _cloudSpeed;

        /// <summary>Noise on the edge, cells.</summary>
        public float EdgeNoise => _edgeNoise;

        /// <summary>Width of the edge's blend, share of a cell.</summary>
        public float EdgeSoftness => _edgeSoftness;

        /// <summary>Seconds the fog takes to clear or close.</summary>
        public float FadeSeconds => _fadeSeconds;

        /// <summary>The Software 1998 look: a harder, still edge and fewer samples.</summary>
        public static FogLook CreateSoftware1998()
        {
            return new FogLook { _edgeNoise = 0.1f, _edgeSoftness = 0.05f, _cloudSpeed = 0.04f, _fadeSeconds = 0f, _steps = 40 };
        }

        /// <summary>A copy (the looks' With… copies).</summary>
        public FogLook Clone() => (FogLook)MemberwiseClone();
    }
}
