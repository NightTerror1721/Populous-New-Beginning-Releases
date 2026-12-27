using System;
using Populous.Presentation.Looks;
using Populous.Presentation.Worlds;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// The world's sky behind the planet. A full-screen triangle drawn before the scene at the far plane; the shader
    /// (<c>Populous/Sky</c>) maps each pixel to the sky plane the way the original's software renderer does, and
    /// <see cref="SkyMotion"/> turns and scrolls that plane with the camera. With a look whose sky is
    /// <see cref="SkyStyle.Layers"/> and a world that has the hardware sky's three layers, it draws them instead, as the 1.5
    /// does (plan F3.17, F3.27): the backdrop stretched over the sky rectangle (<c>Populous/SkyLayers</c>) and the two cloud
    /// layers through the cloud mesh <see cref="SkyMesh"/> (<c>Populous/SkyClouds</c>); otherwise the palette sky.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // after the camera has moved
    public sealed class SkyView : MonoBehaviour
    {
        /// <summary>The original's horizon row of the sky on a 480-pixel-high screen (view preset 0).</summary>
        public const float OriginalHorizonRow = 222f;

        [SerializeField, Tooltip("Material of the sky (Populous/Sky shader).")]
        private Material _material;

        [SerializeField, Tooltip("Material of the hardware sky (Populous/SkyLayers shader); empty = palette sky only.")]
        private Material _layersMaterial;

        [SerializeField, Tooltip("Material of the hardware sky's clouds (Populous/SkyClouds shader); empty = no clouds.")]
        private Material _cloudsMaterial;

        [SerializeField, Tooltip("How the sky is drawn (F3.14); empty = the palette sky.")]
        private TerrainLook _look;

        [SerializeField, Tooltip("Row, on a 480-pixel-high screen, where the sky reaches the horizon (original: 222).")]
        private float _horizonRow = OriginalHorizonRow;

        private readonly SkyMotion _motion = new SkyMotion();
        private float _rimRow = -1f;
        private Mesh _triangle;
        private Mesh _clouds;
        private float _rectangleRows = -1f;
        private float _coverRows = -1f;
        private float _screenRows = -1f;
        private readonly Vector3[] _cloudPositions = new Vector3[SkyMesh.PointCount];
        private readonly Vector2[] _cloudLayer1 = new Vector2[SkyMesh.PointCount];
        private readonly Vector2[] _cloudLayer2 = new Vector2[SkyMesh.PointCount];
        private readonly Color[] _cloudAlphas = new Color[SkyMesh.PointCount];

        private static readonly int SkyTextureId = Shader.PropertyToID("_SkyTex");
        private static readonly int SkyStateId = Shader.PropertyToID("_SkyState");
        private static readonly int SkyFillId = Shader.PropertyToID("_SkyFill");
        private static readonly int BackgroundId = Shader.PropertyToID("_SkyBackground");
        private static readonly int Clouds1Id = Shader.PropertyToID("_SkyClouds1");
        private static readonly int Clouds2Id = Shader.PropertyToID("_SkyClouds2");
        private static readonly int RectangleId = Shader.PropertyToID("_SkyRect");
        private static readonly int FlashId = Shader.PropertyToID("_SkyFlash");
        private Vector4 _flash;

        /// <summary>The material the sky uses.</summary>
        public Material Material
        {
            get => _material;
            set
            {
                _material = value;
                SetVector(value, _flash); // a flash showing now reaches the new material too
            }
        }

        /// <summary>The material of the hardware sky's layers, or null.</summary>
        public Material LayersMaterial
        {
            get => _layersMaterial;
            set
            {
                _layersMaterial = value;
                SetVector(value, _flash); // a flash showing now reaches the new material too
            }
        }

        /// <summary>The material of the hardware sky's cloud layers, or null.</summary>
        public Material CloudsMaterial
        {
            get => _cloudsMaterial;
            set
            {
                _cloudsMaterial = value;
                SetVector(value, _flash); // a flash showing now reaches the new material too
            }
        }

        /// <summary>True when the bound world is drawn with the hardware sky's layers (set by <see cref="Bind"/>).</summary>
        public bool UsesLayers { get; private set; }

        /// <summary>How the sky is drawn; null = the palette sky. Read by <see cref="Bind"/>.</summary>
        public TerrainLook Look
        {
            get => _look;
            set => _look = value;
        }

        /// <summary>The motion state (angle and offset).</summary>
        public SkyMotion Motion => _motion;

        /// <summary>The bound world, or null.</summary>
        public WorldAsset World { get; private set; }

        /// <summary>The defeat flash this frame: the tribe's colour (rgb) and its share 0 … 1 (a); 0 = none.</summary>
        public Vector4 Flash => _flash;

        /// <summary>
        /// Tints the whole sky (backdrop and clouds, or the palette sky) toward <paramref name="colour"/> by
        /// <paramref name="share"/> (½ the blend table).
        /// </summary>
        public void SetFlash(Color colour, float share)
        {
            Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour; // as the sampled sky
            var flash = new Vector4(c.r, c.g, c.b, Mathf.Clamp01(share));
            if (flash == _flash)
            {
                return;
            }

            _flash = flash;
            SetVector(_material, flash);
            SetVector(_layersMaterial, flash);
            SetVector(_cloudsMaterial, flash);
        }

        private static void SetVector(Material material, Vector4 flash)
        {
            if (material != null)
            {
                material.SetVector(FlashId, flash);
            }
        }

        /// <summary>Uses the sky of <paramref name="world"/> and starts its motion again.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
        public void Bind(WorldAsset world)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
            _motion.Reset();
            UsesLayers = _look != null && _look.Sky == SkyStyle.Layers && world.HasSkyLayers && _layersMaterial != null;
            if (UsesLayers)
            {
                _layersMaterial.SetTexture(BackgroundId, world.SkyBackground);
                if (_cloudsMaterial != null)
                {
                    _cloudsMaterial.SetTexture(Clouds1Id, world.SkyClouds1);
                    _cloudsMaterial.SetTexture(Clouds2Id, world.SkyClouds2);
                }
            }
            else if (_material != null)
            {
                _material.SetTexture(SkyTextureId, world.Sky);
            }
        }

        /// <summary>The material drawn this frame, or null.</summary>
        public Material ActiveMaterial => World == null ? null : UsesLayers ? _layersMaterial : _material;

        /// <summary>Stops drawing the sky (the camera's clear colour shows) until the next <see cref="Bind"/>.</summary>
        public void Unbind()
        {
            World = null;
            UsesLayers = false;
            _motion.Reset();
        }

        /// <summary>
        /// Fits the sky to the planet's rim, drawn at <paramref name="rowOf480"/> (on a 480-row screen) this frame
        /// (plan F3.26): the sky's horizon goes there, and below it the horizon's colour fills the screen behind the
        /// planet, so no gap shows at any zoom or tilt.
        /// </summary>
        public void FitToRim(float rowOf480) => _rimRow = Mathf.Max(0f, rowOf480);

        /// <summary>Goes back to the original's rule: the sky down to the fixed horizon row only.</summary>
        public void UseFixedHorizon() => _rimRow = -1f;

        /// <summary>
        /// Sets the hardware sky's rectangle this frame (plan F3.27): <paramref name="rectangleRows"/> screen rows from the
        /// top, as the 1.5's clear lines, and the backdrop goes on down to <paramref name="coverRows"/> when the planet's
        /// rim is lower than the rectangle, on a screen <paramref name="screenRows"/> high. Without a call the rectangle is
        /// the fixed horizon row scaled to the screen.
        /// </summary>
        public void SetLayersRectangle(float rectangleRows, float coverRows, float screenRows)
        {
            _rectangleRows = Mathf.Max(0f, rectangleRows);
            _coverRows = Mathf.Max(_rectangleRows, coverRows);
            _screenRows = Mathf.Max(1f, screenRows);
        }

        /// <summary>The hardware sky's rectangle height in screen rows on a screen <paramref name="screenRows"/> high.</summary>
        public float LayersRectangleRows(float screenRows) =>
            _rectangleRows >= 0f ? _rectangleRows : _horizonRow * screenRows / 480f;

        /// <summary>The sky's horizon row on a 480-row screen this frame.</summary>
        public float HorizonRow => _rimRow >= 0f ? _rimRow : _horizonRow;

        /// <summary>The original's fixed horizon row on a 480-row screen (the mode's, or 222).</summary>
        public float FixedHorizonRow => _horizonRow;

        /// <summary>True when the sky follows the planet's rim (<see cref="FitToRim"/>).</summary>
        public bool FitsTheRim => _rimRow >= 0f;

        /// <summary>
        /// Moves the sky after the camera moved: position in world units (512 per cell), heading in 2,048 steps, and
        /// the map's side in world units.
        /// </summary>
        public void Follow(int xUnits, int zUnits, int headingSteps, int worldUnits, float headingFraction = 0f) =>
            _motion.Follow(xUnits, zUnits, headingSteps, worldUnits, headingFraction);

        private void LateUpdate()
        {
            Material material = ActiveMaterial;
            if (material == null)
            {
                return;
            }

            if (UsesLayers)
            {
                DrawLayers(material);
                return;
            }

            material.SetVector(SkyStateId, new Vector4(
                _motion.OffsetU / 128f, _motion.OffsetV / 128f, _motion.SmoothAngleSteps * (2f * Mathf.PI / 2048f), HorizonRow));
            material.SetFloat(SkyFillId, FitsTheRim ? 1f : 0f);
            Graphics.RenderMesh(Params(material), Triangle(), 0, Matrix4x4.identity);
        }

        // The 1.5's order: the backdrop over the rectangle, then both cloud layers through the mesh.
        private void DrawLayers(Material backdrop)
        {
            float screenRows = _screenRows > 0f ? _screenRows : Mathf.Max(1, Screen.height);
            float rectangle = LayersRectangleRows(screenRows);
            float cover = _coverRows >= 0f ? Mathf.Max(rectangle, _coverRows) : rectangle;
            if (cover <= 0f)
            {
                return;
            }

            backdrop.SetVector(RectangleId, new Vector4(rectangle, cover, 0f, 0f));
            Graphics.RenderMesh(Params(backdrop), Triangle(), 0, Matrix4x4.identity);
            if (_cloudsMaterial == null || rectangle <= 0f)
            {
                return;
            }

            SkyMesh.Fill(rectangle, screenRows, _motion.OffsetU / 128f, _motion.OffsetV / 128f,
                _motion.SmoothAngleSteps * (2f * Mathf.PI / 2048f), _cloudPositions, _cloudLayer1, _cloudLayer2, _cloudAlphas);
            Mesh clouds = Clouds();
            clouds.SetVertices(_cloudPositions);
            clouds.SetUVs(0, _cloudLayer1);
            clouds.SetUVs(1, _cloudLayer2);
            clouds.SetColors(_cloudAlphas);
            Graphics.RenderMesh(Params(_cloudsMaterial), clouds, 0, Matrix4x4.identity);
        }

        private RenderParams Params(Material material) => new RenderParams(material)
        {
            layer = gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e6f),
        };

        private Mesh Clouds()
        {
            if (_clouds == null)
            {
                _clouds = new Mesh { name = "Sky clouds" };
                _clouds.MarkDynamic();
                _clouds.SetVertices(_cloudPositions);
                _clouds.SetIndices(SkyMesh.Triangles, MeshTopology.Triangles, 0, false);
                _clouds.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            }

            return _clouds;
        }

        // One triangle that covers the screen; the vertex shader places it in clip space.
        private Mesh Triangle()
        {
            if (_triangle == null)
            {
                _triangle = new Mesh { name = "Sky triangle" };
                _triangle.SetVertices(new[] { new Vector3(-1f, -1f, 0f), new Vector3(-1f, 3f, 0f), new Vector3(3f, -1f, 0f) });
                _triangle.SetIndices(new[] { 0, 1, 2 }, MeshTopology.Triangles, 0, false);
                _triangle.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            }

            return _triangle;
        }

        private void OnDestroy()
        {
            Release(_triangle);
            Release(_clouds);
        }

        private static void Release(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }
        }
    }
}
