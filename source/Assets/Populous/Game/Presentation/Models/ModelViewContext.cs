using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// What every model view of a match shares (plan F5.8): the looks of the level's model set, resolved once per
    /// (kind, definition, variant), and per owner (colour slot) one material on the current world's atlas for meshes
    /// (<c>Populous/EntityModel</c>) and one for sprites (<c>Populous/EntitySprite</c>, the billboard quad of the people).
    /// Built once; the views only read it, except for the first lookup of a look, which is cached.
    /// </summary>
    public sealed class ModelViewContext : IDisposable
    {
        /// <summary>
        /// Colour slots of the materials (plan F19.4.4): one per owner (0 = neutral, 1-8 the tribes), each with the same atlas
        /// and shade mask, recoloured with its tribe's ramp (<c>TribeRecolour.hlsl</c>).
        /// </summary>
        public const int ColourSlots = TribeId.MaxTribes + 1;

        /// <summary>
        /// EntityModel's <c>_FogMover</c> (F13.12): 1 on what moves or happens (vehicles, wrecks, hunters, flying faces), drawn only
        /// where the viewer sees now; the rest stays wherever it is explored.
        /// </summary>
        public static readonly int FogMoverId = Shader.PropertyToID("_FogMover");

        private static readonly int CullBackId = Shader.PropertyToID("_CullBack");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int FlamePassId = Shader.PropertyToID("_FlamePass");
        private static readonly int MaskTexId = Shader.PropertyToID("_MaskTex");
        private static readonly int TribeId_ = Shader.PropertyToID("_Tribe");

        private readonly Dictionary<long, ModelLook> _looks = new Dictionary<long, ModelLook>();
        private readonly Material[] _materials = new Material[ColourSlots];
        private readonly Material[] _spriteMaterials = new Material[ColourSlots];
        private readonly Material[] _flameMaterials = new Material[ColourSlots];
        private readonly Material[][] _opaqueOnly = new Material[ColourSlots][];
        private readonly Material[][] _withFlames = new Material[ColourSlots][];
        private readonly Material[] _placeholderOnly;
        private readonly Material[][] _spriteOnly = new Material[ColourSlots][];
        private readonly Dictionary<Mesh, bool> _blendedMeshes = new Dictionary<Mesh, bool>();
        private readonly Dictionary<Mesh, Vector3[]> _points = new Dictionary<Mesh, Vector3[]>();
        private readonly Texture2D _placeholderTexture;
        private readonly Shader _shader;
        private MatchDefinitions _definitions;
        private string _setId;
        private bool _cullBackFaces = true;

        /// <summary>
        /// A context. <paramref name="spriteShader"/> draws the sprite models (null: they show the placeholder);
        /// <paramref name="unitsPerPixel"/> is the world size of a sprite pixel, the people's (a 96-pixel cell is
        /// <c>cellWorldHeight</c> tall), so a plant keeps its size next to a brave.
        /// </summary>
        public ModelViewContext(ModelAppearanceCatalog catalog, Shader shader, TerrainScale scale, TribeAppearanceSet tribes,
            Shader spriteShader = null, float unitsPerPixel = 0f)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _shader = shader != null ? shader : throw new ArgumentNullException(nameof(shader));
            Scale = scale;
            Tribes = tribes;
            for (int i = 0; i < ColourSlots; i++)
            {
                _materials[i] = new Material(_shader) { name = "Models of owner " + i, hideFlags = HideFlags.DontSave };
                _materials[i].SetFloat(TribeId_, i);

                // The blended faces (the flames, mode 0x20) again, alpha blended after the opaque scene without
                // writing depth: the same shader with its flame switch on, in the transparent queue.
                _flameMaterials[i] = new Material(_shader) { name = "Model flames of owner " + i, hideFlags = HideFlags.DontSave };
                _flameMaterials[i].SetFloat(TribeId_, i);
                _flameMaterials[i].SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                _flameMaterials[i].SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
                _flameMaterials[i].SetFloat(ZWriteId, 0f);
                _flameMaterials[i].SetFloat(FlamePassId, 1f);
                _flameMaterials[i].renderQueue = (int)RenderQueue.Transparent;
                _materials[i].SetFloat(CullBackId, 1f);
                _flameMaterials[i].SetFloat(CullBackId, 1f);
                _opaqueOnly[i] = new[] { _materials[i] };
                _withFlames[i] = new[] { _materials[i], _flameMaterials[i] };
            }

            if (spriteShader != null)
            {
                for (int i = 0; i < ColourSlots; i++)
                {
                    _spriteMaterials[i] = new Material(spriteShader) { name = "Model sprites of owner " + i, hideFlags = HideFlags.DontSave };
                    _spriteOnly[i] = new[] { _spriteMaterials[i] };
                }

                Quad = PersonViewContext.BuildQuad("Model sprite quad");
            }

            UnitsPerPixel = unitsPerPixel > 0f ? unitsPerPixel : DefaultUnitsPerPixel;
            _placeholderTexture = PlaceholderModel.BuildTexture();
            PlaceholderMaterial = new Material(_shader) { name = "Model placeholder", hideFlags = HideFlags.DontSave, mainTexture = _placeholderTexture };
            _placeholderOnly = new[] { PlaceholderMaterial };
        }

        /// <summary>A sprite pixel's world size when none is given: a 96-pixel cell one unit tall.</summary>
        public const float DefaultUnitsPerPixel = 1f / 96f;

        /// <summary>World size of one sprite pixel.</summary>
        public float UnitsPerPixel { get; }

        /// <summary>The billboard quad of the sprite models (null without a sprite shader).</summary>
        public Mesh Quad { get; }

        /// <summary>The drawn surface (ground or sea swell); vehicles are lifted onto it so they float on the waves.</summary>
        public Populous.Presentation.Cameras.TerrainPicker Surface { get; set; }

        /// <summary>What the viewer is shown under the grey fog (F13.12; null: everything as it is).</summary>
        public Populous.Presentation.Fog.ViewerSight Sight { get; set; }

        /// <summary>True when sprite models can be drawn.</summary>
        public bool DrawsSprites => Quad != null;

        /// <summary>How sprites keep their size on screen (the people's setting; set by the owner of the views).</summary>
        public PersonSizing Sizing { get; set; } = PersonSizing.Original;

        /// <summary>Distance from the eye to the view's focus along the view direction this frame (Unity units).</summary>
        public float FocusDepth { get; set; }

        /// <summary>The magenta material of the placeholder cube.</summary>
        public Material PlaceholderMaterial { get; }

        /// <summary>The models.</summary>
        public ModelAppearanceCatalog Catalog { get; }

        /// <summary>Vertical scale of the terrain (models stand at their altitude on it).</summary>
        public TerrainScale Scale { get; }

        /// <summary>Each owner's name and UI colour (may be null).</summary>
        public TribeAppearanceSet Tribes { get; }

        /// <summary>The world whose atlas is on the materials.</summary>
        public string WorldId { get; private set; }

        /// <summary>
        /// Culls back faces (default on) except on buildings being built: the original's plain model draw emits a face only
        /// when its screen winding test is positive, its masked draw of stages 0–3 both windings. Off draws both sides always,
        /// for a comparison; then the dark ceiling of the boat hut shows through its doorway.
        /// </summary>
        public bool CullBackFaces
        {
            get => _cullBackFaces;
            set
            {
                if (value == _cullBackFaces)
                {
                    return;
                }

                _cullBackFaces = value;
                float cull = value ? 1f : 0f;
                for (int i = 0; i < ColourSlots; i++)
                {
                    _materials[i].SetFloat(CullBackId, cull);
                    _flameMaterials[i].SetFloat(CullBackId, cull);
                }
            }
        }

        /// <summary>Uses the looks of a match's definitions in a model set (null = the default set).</summary>
        public void BindDefinitions(MatchDefinitions definitions, string modelSet)
        {
            _definitions = definitions;
            _setId = modelSet;
            _looks.Clear();
        }

        /// <summary>
        /// Model layer (0 … 3) of an owner: its building style in the bound match (plan F19.4), the classic rule before one is
        /// bound; neutral 0.
        /// </summary>
        public int LayerOf(TribeId owner) =>
            (_definitions?.Looks ?? Populous.Data.Looks.MatchTribeLooks.Classic).BuildingLayerOf(owner);

        /// <summary>Puts a world's atlases on the materials.</summary>
        public void SetWorld(string worldId)
        {
            WorldId = worldId;
            Catalog.TryGetAtlas(worldId, 0, out Texture2D atlas);
            Texture texture = atlas != null ? atlas : Texture2D.whiteTexture;
            Catalog.TryGetAtlasMask(worldId, out Texture2D maskTexture);
            Texture mask = maskTexture != null ? maskTexture : Texture2D.blackTexture;
            for (int slot = 0; slot < ColourSlots; slot++)
            {
                _materials[slot].mainTexture = texture;
                _materials[slot].SetTexture(MaskTexId, mask);
                _flameMaterials[slot].mainTexture = texture;
                _flameMaterials[slot].SetTexture(MaskTexId, mask); // blended faces take the tribe colours too (the boat's sail, mode 0x16)
                if (_spriteMaterials[slot] != null)
                {
                    _spriteMaterials[slot].mainTexture = texture;
                }
            }
        }

        /// <summary>The look of a definition and variant of a kind (scenery or building); the placeholder when unknown.</summary>
        public ModelLook LookOf(EntityKind kind, DefinitionIndex definition, int variant)
        {
            long key = ((long)kind << 56) | ((long)(uint)definition.Value << 24) | (uint)(variant & 0xFFFFFF);
            if (_looks.TryGetValue(key, out ModelLook look))
            {
                return look;
            }

            string id = IdOf(kind, definition);
            if (id == null)
            {
                look = Catalog.Placeholder;
            }
            else
            {
                Catalog.TryGetLook(_setId, kind, id, variant, out look);
            }

            _looks[key] = look;
            return look;
        }

        /// <summary>
        /// Which choice of its look an entity of <paramref name="kind"/> shows at <paramref name="position"/> (the one rule
        /// for the model drawn and the points of that model, such as a hut's chimney).
        /// </summary>
        public int ChoiceOf(EntityKind kind, DefinitionIndex definition, int variant, Populous.Core.Spatial.WorldCoord position) =>
            LookOf(kind, definition, variant).ChoiceFor(position.RawX / Populous.Core.Spatial.WorldCoord.SubUnitsPerUnit, position.RawZ / Populous.Core.Spatial.WorldCoord.SubUnitsPerUnit);

        /// <summary>
        /// The look bound to a definition id that the match may not have (a view-only object, such as the guard post marker
        /// of plan F9.14); the placeholder when the set has none.
        /// </summary>
        public ModelLook LookOfId(EntityKind kind, string id)
        {
            return Catalog.TryGetLook(_setId, kind, id, 0, out ModelLook look) ? look : Catalog.Placeholder;
        }

        /// <summary>The material of an owner (its colour slot).</summary>
        public Material MaterialFor(TribeId owner) => _materials[SlotOf(owner)];

        /// <summary>Frames of the animated flame in the atlases (the manifest's; 0 = none).</summary>
        public int FlameFrames => Catalog.Manifest != null ? Catalog.Manifest.FlameFrames : 0;

        /// <summary>
        /// The materials of a mesh of an owner: the opaque one, and the flame one too when the mesh has blended faces (a
        /// renderer with more materials than sub-meshes draws its last sub-mesh again with each extra one). The arrays are
        /// shared; do not change them.
        /// </summary>
        public Material[] MaterialsFor(Mesh mesh, TribeId owner)
        {
            int slot = SlotOf(owner);
            return HasBlendedFaces(mesh) ? _withFlames[slot] : _opaqueOnly[slot];
        }

        /// <summary>Mesh shapes for picking on screen (plan F6.7).</summary>
        public MeshShapeCache Shapes { get; } = new MeshShapeCache();

        /// <summary>The placeholder's materials (shared; do not change).</summary>
        public Material[] PlaceholderMaterials => _placeholderOnly;

        /// <summary>
        /// True when a mesh has faces of the blended mode (the green vertex channel, written by the model importer);
        /// read once per mesh. A mesh that is not readable counts as having none.
        /// </summary>
        public bool HasBlendedFaces(Mesh mesh)
        {
            if (mesh == null)
            {
                return false;
            }

            if (_blendedMeshes.TryGetValue(mesh, out bool blended))
            {
                return blended;
            }

            blended = false;
            if (mesh.isReadable)
            {
                var colours = new List<Color32>(mesh.vertexCount);
                mesh.GetColors(colours);
                for (int i = 0; i < colours.Count && !blended; i++)
                {
                    blended = colours[i].g >= 128;
                }
            }

            _blendedMeshes[mesh] = blended;
            return blended;
        }

        /// <summary>The sprite material of an owner (null without a sprite shader; sprites are never tribe-coloured).</summary>
        public Material SpriteMaterialFor(TribeId owner) => _spriteMaterials[SlotOf(owner)];

        /// <summary>The sprite material of an owner, as a renderer's material list (shared; do not change).</summary>
        public Material[] SpriteMaterialsFor(TribeId owner) => _spriteOnly[SlotOf(owner)];

        /// <summary>The animation tick of the sites' keyframes (plan F12.5.6): game turns, advanced once a frame by the viewer.</summary>
        public AnimationClock SiteClock { get; } = new AnimationClock();

        /// <summary>Where the sites' loop sounds go (plan F14.7: the stone head 0xc1), or null.</summary>
        public Populous.Presentation.Effects.IEffectSounds Sounds { get; set; }

        /// <summary>The dust the sites going down or coming up raise this frame (plan F12.5.4; the effects view plays it).</summary>
        public ModelPuffs Dust { get; } = new ModelPuffs(ModelPuffRules.SiteDust());

        /// <summary>The splashes sinking wrecks and scenery raise this frame (flag3 0x200000; the effects view plays
        /// them).</summary>
        public ModelPuffs Splashes { get; } = new ModelPuffs(ModelPuffRules.SinkingSplash());

        /// <summary>The points of a keyframe mesh, read once per mesh (null when it is missing or not readable). Shared; do not change them.</summary>
        public Vector3[] PointsOf(Mesh mesh)
        {
            if (mesh == null)
            {
                return null;
            }

            if (!_points.TryGetValue(mesh, out Vector3[] points))
            {
                points = mesh.isReadable ? mesh.vertices : null;
                _points[mesh] = points;
            }

            return points;
        }

        /// <summary>The atlas texture (the same for every owner; pixel sizes for the sprite rectangles).</summary>
        public Texture AtlasFor(TribeId owner) => _materials[0].mainTexture;

        /// <summary>The atlas's shade mask (black when the world has none).</summary>
        public Texture AtlasMask => _materials[0].GetTexture(MaskTexId);

        /// <summary>Destroys the materials.</summary>
        public void Dispose()
        {
            DestroyObject(PlaceholderMaterial);
            DestroyObject(_placeholderTexture);
            DestroyObject(Quad);
            for (int i = 0; i < _spriteMaterials.Length; i++)
            {
                DestroyObject(_spriteMaterials[i]);
                _spriteMaterials[i] = null;
            }

            _blendedMeshes.Clear();
            _points.Clear();
            for (int i = 0; i < _flameMaterials.Length; i++)
            {
                DestroyObject(_flameMaterials[i]);
                _flameMaterials[i] = null;
            }

            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] == null)
                {
                    continue;
                }

                DestroyObject(_materials[i]);
                _materials[i] = null;
            }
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

        private static int SlotOf(TribeId owner) => owner.Raw < ColourSlots ? owner.Raw : 0;

        private string IdOf(EntityKind kind, DefinitionIndex definition)
        {
            if (_definitions == null)
            {
                return null;
            }

            switch (kind)
            {
                case EntityKind.Scenery:
                    return definition.Value < _definitions.SceneryCount ? _definitions.Scenery(definition).Id : null;
                case EntityKind.Building:
                    return definition.Value < _definitions.BuildingCount ? _definitions.Building(definition).Id : null;
                case EntityKind.Vehicle:
                    return definition.Value < _definitions.VehicleCount ? _definitions.Vehicle(definition).Id : null;
                case EntityKind.Unit:
                    return definition.Value < _definitions.UnitCount ? _definitions.Unit(definition).Id : null;
                default:
                    return null;
            }
        }
    }
}
