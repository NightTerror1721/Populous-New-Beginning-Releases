using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Worlds
{
    /// <summary>
    /// One world ("skin"): who it is, how to show and classify it, and everything the terrain, water and sky need. The importer
    /// generates the original worlds; a hand-made world is the same asset filled in the inspector. Levels name it by
    /// <see cref="Id"/>; the <see cref="WorldCatalog"/> finds it. Later phases add the world-dependent graphics of objects here
    /// (F5, F9).
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/World", fileName = "World")]
    public sealed class WorldAsset : ScriptableObject
    {
        /// <summary>Bytes of <see cref="HeightColours"/>: 1,152 colour heights × 256 light levels.</summary>
        public const int HeightColourBytes = 1152 * 256;

        /// <summary>Bytes of <see cref="SlopeColours"/>: 64 slope rows × 128 colour codes.</summary>
        public const int SlopeColourBytes = 64 * 128;

        /// <summary>Bytes of <see cref="Noise"/> and <see cref="WaterNoise"/>: 256 × 256.</summary>
        public const int NoiseBytes = 256 * 256;

        [Header("Identity")]
        [SerializeField, Tooltip("\"<namespace>/<name>\", e.g. original/<name> (WorldIds).")]
        private string _id = string.Empty;

        [SerializeField, Tooltip("Key of the world's name in the Worlds localization table.")]
        private string _displayNameKey = string.Empty;

        [SerializeField]
        private WorldOrigin _origin = WorldOrigin.Custom;

        [SerializeField, Tooltip("Free classification: campaign, snow, desert…")]
        private string[] _tags = Array.Empty<string>();

        [SerializeField, Tooltip("Landscape character of an original world (traceability only); empty otherwise.")]
        private string _sourceLetter = string.Empty;

        [Header("Graphics")]
        [SerializeField, Tooltip("256 × 1 palette, point filtering.")]
        private Texture2D _palette;

        [SerializeField, Tooltip("Sky with the palette applied, point filtering, repeats on X.")]
        private Texture2D _sky;

        [SerializeField, Tooltip("Height-colour table (.bytes, 294,912).")]
        private TextAsset _heightColours;

        [SerializeField, Tooltip("Slope-colour table (.bytes, 8,192).")]
        private TextAsset _slopeColours;

        [SerializeField, Tooltip("Noise map of the terrain texture and the sea colours (.bytes, 65,536, signed).")]
        private TextAsset _noise;

        [SerializeField, Tooltip("Wave map of the sea vertices (.bytes, 65,536).")]
        private TextAsset _waterNoise;

        [SerializeField, Tooltip("Light table: 64 levels × 256 palette indices, level 32 = identity (.bytes, 16,384). Software look.")]
        private TextAsset _fade;

        [Header("Hardware sky (optional)")]
        [SerializeField, Tooltip("Backdrop of the hardware sky (128 × 128, stretched, fixed). Empty = palette sky only.")]
        private Texture2D _skyBackground;

        [SerializeField, Tooltip("First cloud layer of the hardware sky (512 × 512, repeats).")]
        private Texture2D _skyClouds1;

        [SerializeField, Tooltip("Second cloud layer of the hardware sky (512 × 512, repeats, flatter).")]
        private Texture2D _skyClouds2;

        [NonSerialized]
        private Action<WorldAsset> _load;

        /// <summary>The localization key of the name of world <paramref name="id"/>, for the original worlds.</summary>
        public static string DisplayKeyOf(string id) => "worlds." + id.Replace('/', '.');

        /// <summary>The world id (<c>Populous.Data.Worlds.WorldIds</c>).</summary>
        public string Id => _id;

        /// <summary>Localization key of the name.</summary>
        public string DisplayNameKey => _displayNameKey;

        /// <summary>Where the world comes from.</summary>
        public WorldOrigin Origin => _origin;

        /// <summary>Classification tags (never null).</summary>
        public IReadOnlyList<string> Tags => _tags ?? Array.Empty<string>();

        /// <summary>Landscape character of an original world, empty otherwise.</summary>
        public string SourceLetter => _sourceLetter;

        /// <summary>256-colour palette.</summary>
        public Texture2D Palette => Loaded()._palette;

        /// <summary>Sky texture.</summary>
        public Texture2D Sky => Loaded()._sky;

        /// <summary>Height-colour table.</summary>
        public TextAsset HeightColours => Loaded()._heightColours;

        /// <summary>Slope-colour table.</summary>
        public TextAsset SlopeColours => Loaded()._slopeColours;

        /// <summary>Terrain noise map.</summary>
        public TextAsset Noise => Loaded()._noise;

        /// <summary>Sea wave map.</summary>
        public TextAsset WaterNoise => Loaded()._waterNoise;

        /// <summary>Light table (64 × 256), or null when not imported.</summary>
        public TextAsset Fade => Loaded()._fade;

        /// <summary>Backdrop of the hardware sky, or null.</summary>
        public Texture2D SkyBackground => Loaded()._skyBackground;

        /// <summary>First cloud layer of the hardware sky, or null.</summary>
        public Texture2D SkyClouds1 => Loaded()._skyClouds1;

        /// <summary>Second cloud layer of the hardware sky, or null.</summary>
        public Texture2D SkyClouds2 => Loaded()._skyClouds2;

        /// <summary>True when the world has all three layers of the hardware sky.</summary>
        public bool HasSkyLayers => SkyBackground != null && SkyClouds1 != null && SkyClouds2 != null;

        /// <summary>True when the tag is present (ordinal).</summary>
        public bool HasTag(string tag) => _tags != null && Array.IndexOf(_tags, tag) >= 0;

        /// <summary>Sets the identity (importer and tests).</summary>
        internal void SetIdentity(string id, string displayNameKey, WorldOrigin origin, string sourceLetter, string[] tags)
        {
            _id = id ?? string.Empty;
            _displayNameKey = displayNameKey ?? string.Empty;
            _origin = origin;
            _sourceLetter = sourceLetter ?? string.Empty;
            _tags = tags ?? Array.Empty<string>();
        }

        /// <summary>
        /// Leaves the graphics to <paramref name="load"/>, called once with this world when something first asks for one of
        /// them: a source of 36 worlds only makes those that are played.
        /// </summary>
        internal void LoadGraphicsWith(Action<WorldAsset> load) => _load = load;

        private WorldAsset Loaded()
        {
            if (_load != null)
            {
                Action<WorldAsset> load = _load;
                _load = null; // first: the loader sets the graphics through this same object
                load(this);
            }

            return this;
        }

        /// <summary>Sets the light table (importer and tests).</summary>
        internal void SetLightTable(TextAsset fade) => _fade = fade;

        /// <summary>Sets the hardware sky's layers (importer and tests); nulls remove them.</summary>
        internal void SetSkyLayers(Texture2D background, Texture2D clouds1, Texture2D clouds2)
        {
            _skyBackground = background;
            _skyClouds1 = clouds1;
            _skyClouds2 = clouds2;
        }

        /// <summary>Sets the graphics (importer and tests).</summary>
        internal void SetGraphics(Texture2D palette, Texture2D sky, TextAsset heightColours, TextAsset slopeColours, TextAsset noise,
            TextAsset waterNoise)
        {
            _palette = palette;
            _sky = sky;
            _heightColours = heightColours;
            _slopeColours = slopeColours;
            _noise = noise;
            _waterNoise = waterNoise;
        }
    }
}
