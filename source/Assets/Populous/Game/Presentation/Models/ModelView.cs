using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Appearance;
using Populous.Presentation.Entities;
using Populous.Presentation.Fog;
using Populous.Presentation.People;
using Populous.Presentation.Selection;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Visibility;
using UnityEngine;
using UnityEngine.Rendering;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// One scenery item or building on screen (plan F5.8, F5.9): the shape of its look (choice by the look's rule, tribe
    /// layer from its owner) with the world's atlas of its owner's art set, standing at its altitude. A mesh is drawn by
    /// <c>Populous/EntityModel</c>, turned by the heading (2,048 steps a turn; +Z towards +X, as the original's rotation);
    /// a sprite (plants, the wood pile, rocks) is an upright quad drawn by <c>Populous/EntitySprite</c> like a person,
    /// at its stored pixel size. Pooled by <see cref="EntityViewRegistry"/>, one pool per kind.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ModelView : MonoBehaviour, IEntityPresenter, IScreenPickable
    {
        /// <summary>Degrees per heading step.</summary>
        public const float DegreesPerStep = 360f / 2048f;

        private static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        private static readonly int QuadId = Shader.PropertyToID("_Quad");
        private static readonly int FlamePhaseId = Shader.PropertyToID("_FlamePhase");
        private static readonly int StageId = Shader.PropertyToID("_Stage");
        private static readonly int JoltId = Shader.PropertyToID("_Jolt");
        private static readonly int JoltShapeId = Shader.PropertyToID("_JoltShape");

        // A blast's jolt in progress: 0 = none; its centre as an offset from the entity, cells.
        private int _joltCounter;
        private Vector2 _joltOffsetCells;
        private Vector2 _joltShape;
        private const int FinishedStage = Populous.Simulation.Buildings.BuildingStages.Complete;
        private const float NoStageRule = -1f; // EntityModel's _Stage for a model that is not a building: every face whole

        private ModelViewContext _context;
        private GroundFollowMesh _groundFollow;
        private float _scale = 1f;
        private EntityKind _kind;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private ModelShape _shape;
        private DefinitionIndex _shownDefinition;
        private TribeId _appliedOwner; // the owner whose layer and colour slot the shape was put on with
        private int _stage = FinishedStage;
        private int _shownStage = FinishedStage;
        private bool _staged; // a building: its faces follow the stage rule, finished ones too
        private float _spriteHeight;
        private Vector4 _spriteQuad;
        private Vector4 _spriteUv;
        private Texture _spriteAtlas;
        private Vector3 _origin;
        private Vector3 _placedAt = new Vector3(float.NaN, float.NaN, float.NaN);
        private Bounds _bounds;
        private bool _hasBounds;
        private Mesh _reachMesh;
        private float _reach = 1f;
        private static readonly Vector3[] SpriteCorners = new Vector3[4];
        private int _shownHeading = int.MinValue;
        private int _shownTilt;

        // A building under attack leans this many angle steps each way (in the original: ±2).
        private const int WobbleSteps = 2;
        private CameraFrame _frame;
        private bool _drawn;
        private bool _ghost; // drawn from the memory alone: Refresh's slot is its record's (F13.12, RememberedModels)
        private ModelLook _look;
        private bool _hasInfoAnchor;
        private Vector3 _infoAnchor;
        private readonly SiteAnimator _site = new SiteAnimator();
        private MorphedMesh _morph;
        private Mesh _siteMesh; // a worship site's morphed copy drawn this frame, or null
        private int _siteTrigger = -1;
        private int _siteChoice;
        private long _siteScanTick = -1;
        private bool _siteDust; // the site goes down or comes up this turn: its points near the ground raise dust
        private int _siteGround; // the ground under it, height units

        /// <inheritdoc />
        public EntityId Id { get; private set; }

        /// <summary>The mesh drawn now (the billboard quad for a sprite; tests and tools).</summary>
        public Mesh Shown => _filter != null ? _filter.sharedMesh : null;

        /// <summary>The shape drawn now, or null before the first refresh.</summary>
        public ModelShape Shape => _shape;

        /// <summary>The frame its animated flame faces start from (0 = the turn's shared frame; tests and tools).</summary>
        public int ShownFlamePhase { get; private set; }

        /// <summary>Sets up a new view for scenery or buildings (the factory calls it once).</summary>
        public void Initialise(ModelViewContext context, EntityKind kind)
        {
            _context = context;
            _kind = kind;
            _filter = gameObject.AddComponent<MeshFilter>();
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.allowOcclusionWhenDynamic = false;
            _block = new MaterialPropertyBlock();
        }

        /// <inheritdoc />
        public void Show(EntityId id)
        {
            Id = id;
            _ghost = false;
            _drawn = false;
            _hasInfoAnchor = false;
            _filter.sharedMesh = null;
            _shape = null;
            _shownDefinition = default;
            _stage = FinishedStage;
            _shownStage = FinishedStage;
            _staged = false;
            _shownHeading = int.MinValue;
            _look = null;
            _site.Reset();
            _siteMesh = null;
            _siteTrigger = -1;
            _siteScanTick = -1;
            _siteChoice = 0;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Shows a thing the viewer remembers and that is gone since (F13.12): <see cref="Refresh"/> then takes the slot of its
        /// memory record, not an entity's.
        /// </summary>
        public void ShowRemembered(EntityId id)
        {
            Show(id);
            _ghost = true;
        }

        // F13.12 PR C: a live building or scenery item out of the viewer's sight is drawn as remembered (its record) or not at
        // all (false); a ghost is its record. record = −1: the live entity.
        private bool TryPickState<T>(MemoryRecords<T> known, int slot, TribeId owner, in EntityTransform place, out int record)
            where T : struct
        {
            record = -1;
            if (_ghost)
            {
                record = known != null ? slot : -1;
                return known != null;
            }

            ViewerSight sight = _context.Sight;
            return sight == null || !sight.Hides(owner, place.Position) || known.TryFind(Id, out record);
        }

        private void DrawNothing()
        {
            _renderer.enabled = false;
            _drawn = false;
            _hasInfoAnchor = false;
            _hasPlanAnchor = false;
        }

        /// <inheritdoc />
        public void Hide()
        {
            Id = EntityId.None;
            _drawn = false;
            _hasInfoAnchor = false;
            if (this == null)
            {
                return; // already destroyed with its root (the scene is closing)
            }

            gameObject.SetActive(false);
        }

        /// <inheritdoc />
        public void Refresh(IWorldView world, int slot, float alpha, in CameraFrame camera)
        {
            EntityTransform place;
            DefinitionIndex definition;
            TribeId owner;
            int variant;
            int tilt = 0;
            bool localTilt = false;
            bool sinking = false; // sinking scenery: its points at the sea's level splash
            bool uneven = false;
            float altitude;
            int record = -1; // the memory record drawn, or −1: the live entity
            if (_kind == EntityKind.Building)
            {
                MemoryRecords<BuildingData> known = _context.Sight?.Buildings;
                if (!TryPickState(known, slot, _ghost ? default : world.Entities.Buildings.Read(slot).Owner,
                    _ghost ? default : world.Entities.Buildings.Read(slot).Transform, out record))
                {
                    DrawNothing();
                    return;
                }

                ref readonly BuildingData building = ref (record >= 0 ? ref known.At(record) : ref world.Entities.Buildings.Read(slot));
                if (building.Phase == BuildingPhase.Plan)
                {
                    // A plan draws only its outline (plan F9.6; the stage look is F9.12). Its info popup points at the
                    // anchor cell on the ground.
                    _renderer.enabled = false;
                    _drawn = false;
                    _hasInfoAnchor = false;
                    Owner = building.Owner;
                    Place = building.Transform.Position;
                    Vector2 planCells = camera.NearestCopy(PersonViewContext.CellsOf(Place.RawX, Place.RawZ));
                    _hasPlanAnchor = camera.IsInView(planCells);
                    if (_hasPlanAnchor)
                    {
                        _planAnchor = camera.Bend(new Vector3(planCells.x, building.Transform.Altitude * _context.Scale.UnitsPerHeight, planCells.y));
                    }

                    return;
                }

                _hasPlanAnchor = false;
                _hasInfoAnchor = false;
                if ((world.Definitions.Building(building.Definition).Definition.Info & Populous.Data.Definitions.InfoModules.Worship) != 0
                    && Populous.Simulation.Buildings.BuildingPoints.TryAttach(world.Definitions, world.Map.Metrics, in building, 0,
                        out Populous.Core.Spatial.WorldCoord point, out int pointHeight))
                {
                    // The vault's popup stalk points at its attach point 0 (0 for every building; 480 over the vault's ground,
                    // by its door), not at its top.
                    Vector2 pointCells = camera.NearestCopy(PersonViewContext.CellsOf(point.RawX, point.RawZ));
                    _hasInfoAnchor = camera.IsInView(pointCells);
                    if (_hasInfoAnchor)
                    {
                        _infoAnchor = camera.Bend(new Vector3(pointCells.x, (building.Transform.Altitude + pointHeight) * _context.Scale.UnitsPerHeight,
                            pointCells.y));
                    }
                }

                place = building.Transform;
                definition = building.Definition;
                owner = building.Owner;
                variant = building.Variant;
                _stage = Populous.Simulation.Buildings.BuildingStages.Shown(in building); // D28: its stage's faces while built (state 1), whole while active, damaged or not (the original draw type 5)
                _staged = true;
                uneven = building.Uneven && record < 0;
                if (building.AttackedTurns > 0 && record < 0)
                {
                    long turn = Populous.Simulation.Buildings.BuildingTurn.Own(world.Tick, building.TurnSeed,
                        System.Math.Max(1, world.Definitions.Converter.TicksPerUnit));
                    int pitch = ((turn + 1) & 2) != 0 ? WobbleSteps : -WobbleSteps;
                    int roll = (turn & 2) != 0 ? WobbleSteps : -WobbleSteps;
                    tilt = (pitch & 0x7ff) | ((roll & 0x7ff) << 11);
                    localTilt = true;
                }
            }
            else if (_kind == EntityKind.Vehicle)
            {
                ref readonly VehicleData vehicle = ref world.Entities.Vehicles.Read(slot);
                place = vehicle.Transform;
                definition = vehicle.Definition;
                owner = vehicle.Owner;
                variant = 0;
                // A sinking boat pitches about its own axis (plan F12.4); a boat leans into a turn or lies on its side on land.
                // The original's positive roll lifts the left side; ours turns the other way about the forward axis (checked in Play).
                tilt = (vehicle.Motion.Tilt & 0x7ff) | ((-vehicle.Movement.Roll & 0x7ff) << 11);
                localTilt = true;
            }
            else
            {
                MemoryRecords<SceneryData> known = _context.Sight?.Scenery;
                if (!TryPickState(known, slot, _ghost ? default : world.Entities.Scenery.Read(slot).Owner,
                    _ghost ? default : world.Entities.Scenery.Read(slot).Transform, out record))
                {
                    DrawNothing();
                    return;
                }

                ref readonly SceneryData scenery = ref (record >= 0 ? ref known.At(record) : ref world.Entities.Scenery.Read(slot));
                place = scenery.Transform;
                definition = scenery.Definition;
                owner = scenery.Owner;
                variant = scenery.Variant;
                tilt = (scenery.Pitch & 0x7ff) | ((scenery.Roll & 0x7ff) << 11);
                localTilt = !scenery.Sinking;
                sinking = scenery.Sinking && record < 0;
                // A statue breaking or broken (break-faces): only the faces of its stage, down to stage 0 once broken (the
                // gargoyle's bare pillar).
                _staged = scenery.Break != Populous.Simulation.Entities.SceneryBreak.Whole;
                _stage = _staged ? Mathf.Clamp(scenery.BreakStage, 0, FinishedStage - 1) : FinishedStage;
            }

            altitude = place.Altitude;
            Vector2 cells = camera.NearestCopy(PersonViewContext.CellsOf(place.Position.RawX, place.Position.RawZ));
            int heading = place.Heading.Steps;
            if (_kind == EntityKind.Scenery && record < 0 && EntityInterpolation.IsMovingThisTurn(in place, world.Tick - 1,
                    System.Math.Max(1, world.Definitions.Converter.TicksPerUnit), alpha, out float slide))
            {
                // Scenery moves once a turn (sinking, Terrain.ScenerySinking; carried round a whirlwind or flying from it,
                // Hazards.WhirlwindCarries): slid over the turn.
                altitude = Mathf.Lerp(place.PreviousAltitude, place.Altitude, slide);
                Vector2 before = camera.NearestCopy(PersonViewContext.CellsOf(place.PreviousPosition.RawX, place.PreviousPosition.RawZ));
                cells = EntityInterpolation.Cells(before, cells, true, slide);
            }
            else if (_kind == EntityKind.Vehicle && EntityInterpolation.IsMovingSpan(in place, world.Tick - 1, alpha, out float glide))
            {
                // A vehicle steps once a turn like a walker (plan F18.1 P0.5): slid over the turn.
                altitude = Mathf.Lerp(place.PreviousAltitude, place.Altitude, glide);
                Vector2 before = camera.NearestCopy(PersonViewContext.CellsOf(place.PreviousPosition.RawX, place.PreviousPosition.RawZ));
                cells = EntityInterpolation.Cells(before, cells, true, glide);
                heading = EntityInterpolation.HeadingSteps(in place, true, glide); // turned smoothly over the turn too
            }

            Owner = owner;
            Place = place.Position;
            ShownDefinition = definition;
            if (!camera.IsInView(cells))
            {
                _renderer.enabled = false;
                _drawn = false;
                return;
            }

            _frame = camera;
            if (_kind == EntityKind.Scenery)
            {
                ApplyWoodScale(world, in (record >= 0 ? ref _context.Sight.Scenery.At(record) : ref world.Entities.Scenery.Read(slot))); // only in view
            }

            var origin = new Vector3(cells.x, altitude * _context.Scale.UnitsPerHeight, cells.y);
            if (_kind == EntityKind.Vehicle && _context.Surface != null)
            {
                origin.y = Mathf.Max(origin.y, _context.Surface.SurfaceUnits(origin));
            }

            if (_kind == EntityKind.Vehicle)
            {
                var stats = world.Definitions.Vehicle(definition).Movement;
                if (stats.Profile.Height == Populous.Data.Definitions.HeightMode.Flight)
                {
                    // Balloons bob (view only), each on its own phase.
                    double turns = (world.Tick + alpha) / stats.TicksPerTurn;
                    origin.y += BalloonBob.OffsetUnits(turns, (int)(Id.Raw & 15)) * _context.Scale.UnitsPerHeight;
                }
            }
            _origin = origin;
            if (_shape != null && (definition != _shownDefinition || owner != _appliedOwner))
            {
                // A hut rebuilt as its next level (plan F9.9, D14): same entity, new definition. A vehicle boarded by another
                // tribe (in the original: owner = the boarder's tribe): its layer and colour slot are the new owner's.
                _shape = null;
            }

            if (_shape == null)
            {
                _shownDefinition = definition;
                ModelLook look = _context.LookOf(_kind, definition, variant);
                _look = look;
                _siteChoice = 0;
                Apply(look.Get(_context.ChoiceOf(_kind, definition, variant, place.Position), _context.LayerOf(owner)), owner,
                    FlamePhase.For(look.FlamePhase, Id, _context.FlameFrames));
            }

            _siteMesh = null;
            _siteDust = false;
            if (record < 0 && _look != null && _look.Site != null && !_shape.IsSprite) // a remembered site keeps the pose it had
            {
                StepSite(world, owner, place.Altitude);
            }

            if (_shape != null && !_shape.IsSprite && _stage != _shownStage)
            {
                ApplyBlock();
            }

            Vector3 up = camera.Up;
            float drop = camera.DropAt((cells - camera.FocusCells).magnitude);
            if (_shape.IsSprite)
            {
                // A billboard: the shader turns it to the camera, so the heading is not used. Bounds as a person's.
                float depth = Vector3.Dot(origin - camera.Position, Vector3.Cross(camera.Right, up));
                float size = 2f * PersonSizingShader.ScaleAt(_context.Sizing, depth, _context.FocusDepth) * _spriteHeight;
                PlaceAt(origin);
                SetBounds(new Bounds(origin - (up * (drop * 0.5f)) + (Vector3.up * (size * 0.5f)),
                    new Vector3((Mathf.Abs(up.x) * drop) + size, (Mathf.Abs(up.y) * drop) + size, (Mathf.Abs(up.z) * drop) + size)));
                MarkDrawn();
                return;
            }

            // The heading and the tilt: the rotation is set only when one changes. Sinking scenery keeps its tilt toward the
            // sea in world axes (Terrain.ScenerySinking).
            if (heading != _shownHeading || tilt != _shownTilt)
            {
                Quaternion yaw = Quaternion.Euler(0f, heading * DegreesPerStep, 0f);
                Quaternion lean = tilt == 0 ? Quaternion.identity : Buildings.SinkingWrecksView.Tilt(tilt & 0x7ff, tilt >> 11);
                transform.localRotation = localTilt ? yaw * lean : lean * yaw;
                _shownHeading = heading;
                _shownTilt = tilt;
            }

            if (_shape.Placement != null)
            {
                // A building's model stands where the original puts it on its shape, off the anchor cell.
                Vector2 offset = _shape.OffsetCells(Simulation.Definitions.FootprintStats.QuarterOf(place.Heading));
                origin.x += offset.x;
                origin.z += offset.y;
                _origin = origin;
            }

            PlaceAt(origin);

            if (_kind == EntityKind.Building && record < 0) // a remembered one keeps the mesh it had
            {
                FollowGround(world, uneven, place, origin);
            }

            // Bounds for culling: the mesh's reach around the origin over the planet's drop there.
            float reach = ReachOf(_filter.sharedMesh);
            SetBounds(new Bounds(origin - (up * (drop * 0.5f)),
                new Vector3((Mathf.Abs(up.x) * drop) + (2f * reach), (Mathf.Abs(up.y) * drop) + (2f * reach), (Mathf.Abs(up.z) * drop) + (2f * reach))));
            MarkDrawn();
            StepJolt();
            if (_siteDust)
            {
                EmitPuffs(_context.Dust, world, in place, altitude, _siteGround);
            }

            if (sinking)
            {
                EmitPuffs(_context.Splashes, world, in place, altitude, 0); // round the sea's level
            }
        }

        // The points of a site going down or coming up that lie just under the ground raise dust where they are; those of
        // sinking scenery at the sea's level splash.
        private void EmitPuffs(ModelPuffs puffs, IWorldView world, in EntityTransform place, float altitude, int level)
        {
            Vector3[] points = _siteMesh != null && _morph != null ? _morph.Points : _context.PointsOf(_shape.Mesh);
            Vector2 offset = _shape.Placement != null
                ? _shape.OffsetCells(Simulation.Definitions.FootprintStats.QuarterOf(place.Heading)) // a building's model off its anchor
                : Vector2.zero;
            long turn = world.Tick / System.Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            puffs.Emit(world.Map, points, transform.localRotation, offset, place.Position, altitude, level,
                _context.Scale.UnitsPerHeight, turn);
        }

        // Writes the position only when it moved: most scenery and buildings stand still, and a transform write dirties the
        // renderer for culling.
        private void PlaceAt(Vector3 origin)
        {
            if (origin.x != _placedAt.x || origin.y != _placedAt.y || origin.z != _placedAt.z)
            {
                _placedAt = origin;
                transform.localPosition = origin;
            }
        }

        // Writes the culling box only when it changed (it follows the camera's drop, so it holds while the camera rests).
        private void SetBounds(Bounds bounds)
        {
            if (bounds.center != _bounds.center || bounds.extents != _bounds.extents || !_hasBounds)
            {
                _bounds = bounds;
                _hasBounds = true;
                _renderer.bounds = bounds;
            }
        }

        private void MarkDrawn()
        {
            if (!_renderer.enabled)
            {
                _renderer.enabled = true;
            }

            _drawn = true;
        }

        // The mesh's reach from its origin, read from the mesh once per mesh shown (Mesh.bounds is a native copy).
        private float ReachOf(Mesh mesh)
        {
            // A ground-following copy is re-bent in place: its box can change under the same mesh, so it is read each time.
            if (mesh != _reachMesh || (_groundFollow != null && mesh == _groundFollow.Mesh) || (mesh != null && mesh == _siteMesh))
            {
                _reachMesh = mesh;
                _reach = mesh != null ? mesh.bounds.center.magnitude + mesh.bounds.extents.magnitude : 1f;
            }

            return _reach;
        }

        // An uneven building's vertices over changed ground stand on it; once even, the shape's own mesh again.
        private void FollowGround(IWorldView world, bool uneven, in EntityTransform place, Vector3 origin)
        {
            Mesh model = _siteMesh != null ? _siteMesh : _shape?.Mesh; // a site's morphed copy, else the shape's own
            if (!uneven || _shape == null || model == null)
            {
                if (model != null && _filter.sharedMesh != model)
                {
                    _filter.sharedMesh = model;
                }

                return;
            }

            _groundFollow ??= new GroundFollowMesh();
            Vector2 offset = _shape.OffsetCells(Simulation.Definitions.FootprintStats.QuarterOf(place.Heading));
            Vector2 cells = PersonViewContext.CellsOf(place.Position.RawX, place.Position.RawZ) + offset;
            bool bent = _siteMesh != null
                ? _groundFollow.Bend(world, model, _morph.Points, _morph.Version, cells, transform.localRotation, origin.y, _context.Scale.UnitsPerHeight)
                : _groundFollow.Bend(world, model, cells, transform.localRotation, origin.y, _context.Scale.UnitsPerHeight);
            Mesh shown = bent ? _groundFollow.Mesh : model;
            if (_filter.sharedMesh != shown)
            {
                _filter.sharedMesh = shown;
            }
        }

        private void OnDestroy()
        {
            _groundFollow?.Release();
            _morph?.Dispose();
        }

        // A worship site (plan F12.5.6): its trigger's state picks the rule (and, for the permanent head, the model); its
        // keyframes, or the vault's door, are drawn blended on the animation tick.
        private void StepSite(IWorldView world, TribeId owner, int altitude)
        {
            SiteLookDefinition site = _look.Site;
            Populous.Simulation.Worship.ISiteBindingsView sites = world.SiteBindings;
            if ((_siteTrigger < 0 && world.Tick != _siteScanTick) || (_siteTrigger >= 0 && sites.SiteOf(_siteTrigger) != Id))
            {
                _siteTrigger = sites.TriggerOf(Id); // a few sites: a scan, once a tick until it is bound
                _siteScanTick = world.Tick;
            }

            int trigger = _siteTrigger;
            if (trigger >= 0)
            {
                ref readonly Populous.Simulation.Worship.SiteRuntime runtime = ref sites.Runtime(trigger);
                // Ours also keeps it while the trigger rests after a fire (Krampus, round 6): the original re-applies the look
                // at the fire and holds frame 1, which reads as a jump; the loop runs on until the rest ends.
                ref readonly Populous.Simulation.Triggers.TriggerState watch = ref world.Triggers.State(trigger);
                if (!watch.Spent && watch.Cooldown <= 0 && runtime.State != Populous.Simulation.Worship.SiteState.Lowering
                    && runtime.State != Populous.Simulation.Worship.SiteState.Rising && runtime.State != Populous.Simulation.Worship.SiteState.Gone)
                {
                    _site.SetState(site, (int)Populous.Simulation.Worship.WorshipSites.LookOf(in watch, runtime.Leader));
                }

                _siteDust = (runtime.State == Populous.Simulation.Worship.SiteState.Lowering || runtime.State == Populous.Simulation.Worship.SiteState.Rising)
                    && runtime.Wait == 0 && (Id.Kind != EntityKind.Building || runtime.Door == Populous.Simulation.Worship.SiteDoor.Closed);
                _siteGround = altitude - runtime.Offset;
            }

            if (_look.Choose == ModelChoiceRule.Site && _site.Choice != _siteChoice)
            {
                _siteChoice = _site.Choice;
                Apply(_look.Get(_siteChoice, _context.LayerOf(owner)), owner, FlamePhase.For(_look.FlamePhase, Id, _context.FlameFrames));
            }

            ModelFrames frames = _shape.Frames;
            Mesh[] keys = _shape.FrameMeshes;
            if (frames == null || keys == null || keys.Length != frames.Count)
            {
                return;
            }

            double turns = _context.SiteClock.Ticks;
            int unitsPerSecond = System.Math.Max(1, world.Definitions.Converter.Source.UnitsPerSecond);
            int from;
            int to;
            float part;
            if (site.Door.IsSet)
            {
                Populous.Simulation.Worship.SiteDoor door = trigger >= 0 ? sites.Runtime(trigger).Door : Populous.Simulation.Worship.SiteDoor.Shut;
                int key = door == Populous.Simulation.Worship.SiteDoor.Shut ? site.Door.Shut
                    : door == Populous.Simulation.Worship.SiteDoor.Open ? site.Door.Open : site.Door.Closed;
                _site.SetDoor(site.Door, System.Math.Min(key, keys.Length - 1), door == Populous.Simulation.Worship.SiteDoor.Closed);
                _site.AdvanceDoor(FramesOf(turns, site.Door.Fps, unitsPerSecond), site.Door, out from, out to, out part);
            }
            else
            {
                if (_site.Advance(FramesOf(turns, site.Fps, unitsPerSecond), frames, out from, out to, out part) && site.LoopSound != null)
                {
                    // Once a loop, at keyframe 1 (the stone head's 0xc1).
                    _context.Sounds?.Play(site.LoopSound, Id, default, owner, Populous.Presentation.Effects.EffectSoundFlags.None);
                }
            }

            _morph ??= new MorphedMesh { Shapes = _context.Shapes };
            _siteMesh = _morph.Show(_shape.Mesh, _context.PointsOf(keys[from]), _context.PointsOf(keys[to]), part);
            if (_siteMesh != null && _filter.sharedMesh != _siteMesh)
            {
                _filter.sharedMesh = _siteMesh;
            }
        }

        // Frames run over turns game turns at fps frames a second of game time (0: one a turn).
        private static double FramesOf(double turns, int fps, int unitsPerSecond) => fps > 0 ? turns * fps / unitsPerSecond : turns;

        // A tree shrinks with its wood: s/6 + 5s/6 × (units + growth) / max.
        private void ApplyWoodScale(Populous.Simulation.IWorldView world, in SceneryData scenery)
        {
            var stats = world.Definitions.Scenery(scenery.Definition);
            if ((stats.Roles & Populous.Data.Definitions.SceneryRoles.Fire) != 0)
            {
                // A spell's fire grows and shrinks: its size in 1/256 while it burns.
                float size = (scenery.Growth & Populous.Simulation.Fire.Ignition.KindledFire) != 0
                    ? (scenery.Growth & 0xffff) / (float)Populous.Simulation.Fire.Ignition.FullFireSize : 1f;
                SetScale(size);

                return;
            }

            if ((stats.Roles & Populous.Data.Definitions.SceneryRoles.Tree) == 0 || stats.Wood <= 0)
            {
                SetScale(1f); // a pooled view that showed a shrunk tree or a small fire
                return;
            }

            int pointsPerUnit = System.Math.Max(1, world.Definitions.Source.Behaviour.Wood.PointsPerUnit);
            float wood = scenery.Wood + ((float)scenery.Growth / pointsPerUnit);
            float scale = (1f / 6f) + ((5f / 6f) * Mathf.Clamp01(wood / stats.Wood));
            SetScale(scale);
        }

        // The wood or fire size, written only when it changed; the transform is not read back.
        private void SetScale(float scale)
        {
            if (!Mathf.Approximately(_scale, scale))
            {
                _scale = scale;
                transform.localScale = new Vector3(scale, scale, scale);
            }
        }

        /// <summary>Where the entity stands, as of the last refresh.</summary>
        public WorldCoord Place { get; private set; }

        /// <summary>The entity's definition, as of the last refresh.</summary>
        public DefinitionIndex ShownDefinition { get; private set; }

        /// <summary>The owner of the entity drawn, as of the last refresh.</summary>
        public TribeId Owner { get; private set; }

        /// <summary>The kind of entity the view draws.</summary>
        public EntityKind Kind => _kind;

        /// <summary>The mesh drawn now (null for a sprite).</summary>
        public Mesh DrawnMesh => IsDrawnMesh ? _filter.sharedMesh : null;

        /// <summary>The atlas the mesh is drawn with (its first material's texture).</summary>
        public Texture DrawnTexture
        {
            get
            {
                Material material = _renderer.sharedMaterial;
                return material != null ? material.mainTexture : null;
            }
        }

        /// <summary>True when the view is drawn this frame, as a mesh or as a sprite (it can be picked and outlined).</summary>
        public bool IsDrawn => _drawn && _shape != null && _filter.sharedMesh != null;

        /// <summary>True when the view is drawn as a sprite this frame (the wood pile, plants, rocks).</summary>
        public bool IsDrawnSprite => IsDrawn && _shape.IsSprite;

        /// <summary>The sprite's atlas (null for a mesh).</summary>
        public Texture SpriteAtlas => IsDrawnSprite ? _spriteAtlas : null;

        /// <summary>The sprite's cell in its atlas: xy = lower-left uv, zw = size (as <c>Populous/EntitySprite</c>'s _UvRect).</summary>
        public Vector4 SpriteUv => _spriteUv;

        /// <summary>
        /// The four corners of the sprite as drawn this frame (lower-left, lower-right, upper-right, upper-left), already
        /// bent with the planet: the quad <c>Populous/EntitySprite</c> builds in its vertex stage (screen-aligned through the
        /// bent foot, grown with depth like a person), each corner moved along its own ray to the depth the shader gives
        /// the whole sprite, its foot's pulled towards the eye by <c>_DepthBias</c> (same pixels, same depth).
        /// </summary>
        public bool TryGetSpriteCorners(Vector3[] corners)
        {
            if (!IsDrawnSprite || corners == null || corners.Length < 4)
            {
                return false;
            }

            Vector3 foot = _frame.Bend(_origin);
            float depth = Mathf.Max(Vector3.Dot(foot - _frame.Position, _frame.Forward), 0.01f);
            Material material = _context.SpriteMaterialFor(Owner);
            float bias = material != null && material.HasProperty(DepthBiasId) ? material.GetFloat(DepthBiasId) : 0f;
            Vector3 pulledFoot = foot + ((_frame.Position - foot).normalized * bias * SpriteDepthMargin);
            float target = Mathf.Max(Vector3.Dot(pulledFoot - _frame.Position, _frame.Forward), 0.01f);
            float grow = PersonSizingShader.ScaleAt(_context.Sizing, depth, _context.FocusDepth);
            for (int i = 0; i < 4; i++)
            {
                float u = i == 1 || i == 2 ? 1f : 0f;
                float v = i >= 2 ? 1f : 0f;
                float cx = (_spriteQuad.x + (u * _spriteQuad.z)) * grow;
                float cy = (_spriteQuad.y + (v * _spriteQuad.w)) * grow;
                Vector3 corner = foot + (_frame.Right * cx) + (_frame.Up * cy);
                float cornerDepth = Mathf.Max(Vector3.Dot(corner - _frame.Position, _frame.Forward), 0.01f);
                corners[i] = _frame.Position + ((corner - _frame.Position) * (target / cornerDepth));
            }

            return true;
        }

        // A little more than the shader's bias, so the outline's mask is never behind the sprite's own depth.
        private const float SpriteDepthMargin = 1.05f;

        private static readonly int DepthBiasId = Shader.PropertyToID("_DepthBias");

        /// <summary>True when the view is drawn as a mesh this frame (it can be outlined).</summary>
        public bool IsDrawnMesh => _drawn && _shape != null && !_shape.IsSprite && _filter.sharedMesh != null;

        /// <summary>The mesh drawn now and where (the outline draws the same; F6.7).</summary>
        public Matrix4x4 LocalToWorld => transform.localToWorldMatrix;

        /// <summary>
        /// The top of the drawn model (its highest vertex: a hut's roof tip, where the chimney smokes and the info popup's
        /// stalk points, plan F9.12, F9.16), lowered while it is built by (4 − stage) / 4 of its height, on the bent planet;
        /// false when not drawn or a sprite.
        /// </summary>
        public bool TryGetTop(out Vector3 top)
        {
            top = default;
            if (!IsDrawnMesh)
            {
                return false;
            }

            Mesh mesh = _filter.sharedMesh;
            if (mesh != _topMesh)
            {
                // Once per shown mesh (vertices copied once, not per frame).
                Vector3[] vertices = mesh.vertices;
                _topLocal = vertices.Length > 0 ? vertices[0] : Vector3.zero;
                for (int i = 1; i < vertices.Length; i++)
                {
                    if (vertices[i].y > _topLocal.y)
                    {
                        _topLocal = vertices[i];
                    }
                }

                _topMesh = mesh;
            }

            Vector3 local = _topLocal;

            if (_stage < FinishedStage)
            {
                local.y *= Mathf.Max(0, _stage) / (float)FinishedStage;
            }

            top = _frame.Bend(transform.localToWorldMatrix.MultiplyPoint3x4(local));
            return true;
        }

        private Mesh _topMesh;
        private Vector3 _topLocal;
        private bool _hasPlanAnchor;
        private Vector3 _planAnchor;

        /// <summary>A plan's point for its info popup: its anchor cell on the ground, bent; false when not a plan in view.</summary>
        public bool TryGetPlanAnchor(out Vector3 at)
        {
            at = _planAnchor;
            return _hasPlanAnchor;
        }

        /// <summary>Where a building's info popup points when its look names a point for it (the vault: attach point 0).</summary>
        public bool TryGetInfoAnchor(out Vector3 at)
        {
            at = _infoAnchor;
            return _hasInfoAnchor;
        }

        /// <inheritdoc />
        public bool TryGetScreenRect(in ScreenProjector projector, out ScreenRect rect)
        {
            rect = default;
            if (!_drawn || _shape == null || _filter.sharedMesh == null)
            {
                return false;
            }

            if (_shape.IsSprite && TryGetSpriteCorners(SpriteCorners))
            {
                // The sprite's quad as drawn (its renderer bounds are a loose box for culling).
                float sxMin = float.MaxValue, syMin = float.MaxValue, sxMax = float.MinValue, syMax = float.MinValue, sDepth = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    if (!projector.TryProject(SpriteCorners[i], out Vector2 screen, out float d))
                    {
                        return false;
                    }

                    sxMin = Mathf.Min(sxMin, screen.x);
                    syMin = Mathf.Min(syMin, screen.y);
                    sxMax = Mathf.Max(sxMax, screen.x);
                    syMax = Mathf.Max(syMax, screen.y);
                    sDepth = Mathf.Min(sDepth, d);
                }

                rect = new ScreenRect(sxMin, syMin, sxMax, syMax, sDepth);
                return true;
            }

            // The mesh's box (the sprite quad's for a sprite, which the shader turns to the camera: its own bounds).
            Bounds box = _shape.IsSprite ? _renderer.bounds : _filter.sharedMesh.bounds;
            Matrix4x4 toWorld = _shape.IsSprite ? Matrix4x4.identity : transform.localToWorldMatrix;
            Vector3 min = box.min;
            Vector3 max = box.max;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue, depth = float.MaxValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                Vector3 world = _shape.IsSprite ? local : _frame.Bend(toWorld.MultiplyPoint3x4(local));
                if (!projector.TryProject(world, out Vector2 screen, out float d))
                {
                    return false;
                }

                xMin = Mathf.Min(xMin, screen.x);
                yMin = Mathf.Min(yMin, screen.y);
                xMax = Mathf.Max(xMax, screen.x);
                yMax = Mathf.Max(yMax, screen.y);
                depth = Mathf.Min(depth, d);
            }

            rect = new ScreenRect(xMin, yMin, xMax, yMax, depth);
            return true;
        }

        /// <summary>
        /// True when <paramref name="pointer"/> is over one of the mesh's triangles as drawn this frame (bent with the
        /// planet), with the depth of the nearest such triangle at the pointer; a sprite or an unreadable mesh is hit within its
        /// rectangle. Called only for views whose rectangle holds the pointer.
        /// </summary>
        public bool HitTest(in ScreenProjector projector, Vector2 pointer, out float depth)
        {
            depth = float.MaxValue;
            if (!TryGetScreenRect(projector, out ScreenRect rect) || !rect.Contains(pointer))
            {
                return false;
            }

            if (_shape.IsSprite || !_context.Shapes.TryGet(_filter.sharedMesh, out Vector3[] vertices, out int[] triangles))
            {
                depth = rect.Depth;
                return true;
            }

            _context.Shapes.Buffers(vertices.Length, out Vector2[] screen, out bool[] visible);
            var depths = _context.Shapes.Depths(vertices.Length);
            Matrix4x4 toWorld = transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
            {
                visible[i] = projector.TryProject(_frame.Bend(toWorld.MultiplyPoint3x4(vertices[i])), out screen[i], out depths[i]);
            }

            bool hit = false;
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (visible[a] && visible[b] && visible[c] && InTriangle(pointer, screen[a], screen[b], screen[c]))
                {
                    hit = true;
                    depth = Mathf.Min(depth, DepthAt(pointer, screen[a], screen[b], screen[c], depths[a], depths[b], depths[c]));
                }
            }

            return hit;
        }

        // Either winding: the signs of the three edge tests agree.
        internal static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = ((p.x - b.x) * (a.y - b.y)) - ((a.x - b.x) * (p.y - b.y));
            float d2 = ((p.x - c.x) * (b.y - c.y)) - ((b.x - c.x) * (p.y - c.y));
            float d3 = ((p.x - a.x) * (c.y - a.y)) - ((c.x - a.x) * (p.y - a.y));
            bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
            bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(negative && positive);
        }

        // The depth of the triangle at p, a point inside it on the screen: 1 / depth is linear there (perspective). A triangle seen
        // edge on gives its nearest vertex.
        internal static float DepthAt(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float depthA, float depthB, float depthC)
        {
            float nearest = Mathf.Min(depthA, Mathf.Min(depthB, depthC));
            float area = ((b.x - a.x) * (c.y - a.y)) - ((c.x - a.x) * (b.y - a.y));
            if (Mathf.Abs(area) < 1e-4f || nearest <= 0f)
            {
                return nearest;
            }

            float weightB = (((p.x - a.x) * (c.y - a.y)) - ((c.x - a.x) * (p.y - a.y))) / area;
            float weightC = (((b.x - a.x) * (p.y - a.y)) - ((p.x - a.x) * (b.y - a.y))) / area;
            float inverse = ((1f - weightB - weightC) / depthA) + (weightB / depthB) + (weightC / depthC);
            return Mathf.Clamp(1f / inverse, nearest, Mathf.Max(depthA, Mathf.Max(depthB, depthC)));
        }

        // Only an entity with a phase of its own (the fire scenery), a building below finished (its stage) or a jolt needs a
        // block; the rest share the material, whose _Stage −1 shows every face (which ignores the stage bits).
        private void ApplyBlock()
        {
            _shownStage = _stage;
            bool mover = _kind == EntityKind.Vehicle;
            if (ShownFlamePhase == 0 && (!_staged || _stage == FinishedStage) && _joltCounter == 0 && !mover)
            {
                _renderer.SetPropertyBlock(null);
                return;
            }

            _block.Clear();
            _block.SetFloat(FlamePhaseId, ShownFlamePhase);
            _block.SetFloat(StageId, _staged ? _stage : NoStageRule);
            _block.SetFloat(ModelViewContext.FogMoverId, mover ? 1f : 0f);
            if (_joltCounter > 0)
            {
                Vector2 centre = new Vector2(_origin.x, _origin.z) + _joltOffsetCells;
                _block.SetVector(JoltId, new Vector4(centre.x, centre.y, _joltCounter, _context.Scale.UnitsPerHeight));
                _block.SetVector(JoltShapeId, new Vector4(_joltShape.x, _joltShape.y, 0f, 0f));
            }

            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>
        /// Starts a blast's jolt on this object unless one runs: the blast cell's centre is <paramref name="offsetCells"/> from
        /// the entity; <paramref name="strength"/> and <paramref name="reach"/> in half units.
        /// </summary>
        public void StartJolt(Vector2 offsetCells, int strength, int reach)
        {
            if (_joltCounter != 0 || _shape == null || _shape.IsSprite)
            {
                return;
            }

            _joltCounter = -1; // armed: the next drawn frame is the first (shift 1)
            _joltOffsetCells = offsetCells;
            _joltShape = new Vector2(strength, reach);
        }

        // One drawn frame of the jolt: counter b → b + 1; frames 1 … 3 bend with shift b, the 4th ends it.
        private void StepJolt()
        {
            if (_joltCounter == 0)
            {
                return;
            }

            _joltCounter = _joltCounter < 0 ? 1 : _joltCounter + 1;
            if (_joltCounter > 3)
            {
                _joltCounter = 0;
            }

            ApplyBlock();
        }

        private void Apply(ModelShape shape, TribeId owner, int flamePhase)
        {
            if (shape.IsSprite && !_context.DrawsSprites)
            {
                shape = _context.Catalog.PlaceholderShape;
            }

            _shape = shape;
            _appliedOwner = owner;
            if (!shape.IsSprite)
            {
                _filter.sharedMesh = shape.Mesh;
                _renderer.sharedMaterials = shape == _context.Catalog.PlaceholderShape ? _context.PlaceholderMaterials : _context.MaterialsFor(shape.Mesh, owner);
                // Only an entity with a phase of its own needs a block (the fire scenery); the rest share the material.
                ShownFlamePhase = flamePhase;
                ApplyBlock();
                return;
            }

            // The rectangle is in atlas pixels from the top-left; Unity's uv runs from the bottom.
            ModelSprite sprite = shape.Sprite;
            Texture atlas = _context.AtlasFor(owner);
            float width = atlas != null && atlas.width > 1 ? atlas.width : 512f;
            float height = atlas != null && atlas.height > 1 ? atlas.height : 1024f;
            float unitsPerPixel = _context.UnitsPerPixel;
            transform.localRotation = Quaternion.identity;
            _shownHeading = int.MinValue;
            _filter.sharedMesh = _context.Quad;
            _renderer.sharedMaterials = _context.SpriteMaterialsFor(owner);
            ShownFlamePhase = 0;
            _block.Clear();
            _block.SetVector(UvRectId, new Vector4(sprite.X / width, 1f - ((sprite.Y + sprite.Height) / height),
                sprite.Width / width, sprite.Height / height));
            _block.SetVector(QuadId, new Vector4(-sprite.PivotX * unitsPerPixel, -(sprite.Height - sprite.PivotY) * unitsPerPixel,
                sprite.Width * unitsPerPixel, sprite.Height * unitsPerPixel));
            _renderer.SetPropertyBlock(_block);
            _spriteHeight = Mathf.Max(sprite.Width, sprite.Height) * unitsPerPixel;
            _spriteAtlas = atlas;
            _spriteUv = new Vector4(sprite.X / width, 1f - ((sprite.Y + sprite.Height) / height), sprite.Width / width, sprite.Height / height);
            _spriteQuad = new Vector4(-sprite.PivotX * unitsPerPixel, -(sprite.Height - sprite.PivotY) * unitsPerPixel,
                sprite.Width * unitsPerPixel, sprite.Height * unitsPerPixel);
        }
    }
}
