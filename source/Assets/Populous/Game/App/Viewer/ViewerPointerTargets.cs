using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Input.Orders;
using Populous.Input.Players;
using Populous.Presentation.Cameras;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Visibility;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's answer to "what is under the pointer" (plan F6.3, F6.5): people from the <see cref="PeoplePicker"/>
    /// (else the building or scenery from the <see cref="ModelPicker"/>, for the outline), else the ground from the <see cref="TerrainPicker"/> on the bent terrain. <see cref="BeginFrame"/> takes the
    /// camera's matrices once and picks under the pointer once (the hover); the controller's questions about the same
    /// point reuse that answer. People and models behind the ground under the pointer are not picked
    /// (<see cref="PointerOcclusion"/>). No allocation.
    /// </summary>
    internal sealed class ViewerPointerTargets : IPointerTargets, IGroundDepth
    {
        private const float PickDistanceCells = 200f;

        private readonly Camera _camera;
        private readonly TerrainView _terrain;
        private readonly PeoplePicker _people;
        private readonly ModelPicker _models;
        private ModelView _modelHover;
        private CellCoord? _postHover;
        private ScreenProjector _projector;
        private Vector2 _pointer;
        private PickResult _hover;
        private bool _groundDone;
        private bool _hasGround;
        private WorldCoord _ground;
        private float _groundDepth;

        public ViewerPointerTargets(Camera camera, TerrainView terrain, PeoplePicker people, ModelPicker models = null)
        {
            _camera = camera;
            _terrain = terrain;
            _people = people;
            _models = models;
        }

        /// <summary>The building or scenery under the pointer this frame when no person is (the hover outline), or null.</summary>
        public ModelView ModelHover => _modelHover;

        /// <summary>The ground picker of the level on screen (null: no ground).</summary>
        public TerrainPicker Picker { get; set; }

        /// <summary>The match on screen (null: no people).</summary>
        public IWorldView World { get; set; }

        /// <summary>The local player's tribe ("own" people, the same-type list).</summary>
        public TribeId Tribe { get; set; }

        /// <summary>True for a spectator (F13.12): the pointer is not limited by the watched tribe's fog.</summary>
        public bool SeesAll { get; set; }

        /// <summary>The local player's guard post markers: the ground of a cell with one is a guard post target.</summary>
        public Populous.Presentation.Guard.GuardPostMarkers GuardPosts { get; set; }

        /// <summary>The local player's guard post models as drawn (picked by their shape).</summary>
        public Populous.Presentation.Guard.GuardPostView GuardPostViews { get; set; }

        /// <summary>
        /// Set before <see cref="BeginFrame"/> while a spell is chosen: the pointer takes what is drawn nearest there, a person
        /// or a model, as the original's pick (in the original: the last thing drawn that holds it), so a spell never goes to
        /// somebody hidden behind a building. Otherwise a person wins over any model, which makes people easier to select.
        /// </summary>
        public bool AimsSpell { get; set; }

        /// <summary>The cell of the guard post marker drawn under the pointer this frame (no person, no nearer model), or null.</summary>
        public CellCoord? PostHover => _postHover;

        /// <summary>The person under the pointer this frame.</summary>
        public PickResult Hover => _hover;

        /// <summary>This frame's camera.</summary>
        public ScreenProjector Projector => _projector;

        // A site the selection can worship now (as its popup: a trigger not spent with a pray time, not lowering; a
        // shamans-only site needs a shaman selected): the cursor shows the pray icon and a click orders worship. Else it is
        // ground.
        private bool Worshippable(EntityId site)
        {
            if (!Populous.Simulation.Worship.WorshipSites.TryReadout(World, site, Tribe, out Populous.Simulation.Worship.SiteReadout readout))
            {
                return false;
            }

            if (!readout.ShamansOnly)
            {
                return true;
            }

            CursorChooser.ReadSelection(World, Tribe, out _, out _, out int shamans);
            return shamans > 0;
        }

        /// <summary>Starts a frame: after the camera and the views have moved.</summary>
        public void BeginFrame(Vector2 pointer)
        {
            _projector = ScreenProjector.For(_camera);
            _pointer = pointer;
            _hasGround = PickGround(pointer, out _ground, out _groundDepth);
            _groundDone = true;
            float maxDepth = PointerOcclusion.MaxDepth(_hasGround, _groundDepth);
            _hover = World != null && _people != null ? _people.Pick(_projector, pointer, maxDepth) : PickResult.Nothing;
            if (_hover.HasUnit && World.Entities.Units.TryRead(_hover.Unit, out int hovered)
                && !Shown(_hover.Owner, World.Entities.Units.Read(hovered).Transform.Position))
            {
                _hover = PickResult.Nothing; // F13.12: no brackets or popup through the fog
            }

            _modelHover = null;
            if (World != null && _models != null)
            {
                _models.MaxDepth = maxDepth;
                // F12: a rider under the pointer outlines its vehicle (no brackets on riders); else a vehicle, then a building
                // or scenery.
                EntityId vehicle = RiderVehicle(_hover);
                _modelHover = !vehicle.IsNone ? _models.ViewOf(vehicle)
                    : AimsSpell ? NearestModel(pointer, _hover.HasUnit ? _hover.Rect.Depth - PersonView.OnLandDepthBias : float.PositiveInfinity)
                    : _hover.HasUnit ? null
                    : _models.PickVehicle(_projector, pointer) ?? _models.Pick(_projector, pointer);
                _modelHover = Shown(_modelHover) ? _modelHover : null; // F13.12: no outline or popup through the fog
                if (AimsSpell && vehicle.IsNone && _modelHover != null)
                {
                    _hover = PickResult.Nothing; // behind it
                }
            }

            // A guard post marker nearer than any model under the pointer is the hovered thing (outline, popup).
            _postHover = null;
            float modelDepth = _modelHover != null ? _models.LastDepth : float.PositiveInfinity;
            if (!_hover.HasUnit && PickPost(pointer, maxDepth, modelDepth, out CellCoord post))
            {
                _postHover = post;
                _modelHover = null;
            }
        }

        // The vehicle, building or scenery drawn nearest under the pointer, if it is nearer than personDepth (infinity: no person
        // there); LastDepth is then its own. A sprite (a pile, a fire) is hit by its whole rectangle: it never hides a person.
        private ModelView NearestModel(Vector2 pointer, float personDepth)
        {
            ModelView vehicle = _models.PickVehicle(_projector, pointer);
            float vehicleDepth = _models.LastDepth;
            ModelView other = _models.Pick(_projector, pointer);
            if (vehicle != null && (other == null || vehicleDepth <= _models.LastDepth))
            {
                other = _models.PickVehicle(_projector, pointer);
            }

            bool hidden = other != null && !float.IsPositiveInfinity(personDepth) && other.IsDrawnSprite;
            return other != null && !hidden && _models.LastDepth < personDepth ? other : null;
        }

        // The guard post marker drawn under screen when no vehicle, building or scenery is drawn nearer there. The posts are
        // as drawn last frame (they refresh after the pointer, with the build preview), so a marker gone since is skipped.
        // knownNearest: the nearest model depth already picked there (BeginFrame), or NaN to pick the models here.
        private bool PickPost(Vector2 screen, float maxDepth, float knownNearest, out CellCoord cell)
        {
            cell = default;
            if (World == null || GuardPostViews == null || !GuardPostViews.TryPick(_projector, screen, maxDepth, out cell, out float depth)
                || (GuardPosts != null && !GuardPosts.Has(cell)))
            {
                return false;
            }

            if (_models == null)
            {
                return true;
            }

            float nearest = knownNearest;
            if (float.IsNaN(nearest))
            {
                _models.MaxDepth = maxDepth;
                nearest = float.PositiveInfinity;
                if (_models.PickVehicle(_projector, screen) != null)
                {
                    nearest = _models.LastDepth;
                }

                if (_models.Pick(_projector, screen) != null)
                {
                    nearest = Mathf.Min(nearest, _models.LastDepth);
                }
            }

            // Trees and piles are targets even when the style leaves scenery out of the hover outline.
            if (!_models.IncludeScenery && _models.PickScenery(_projector, screen) != null)
            {
                nearest = Mathf.Min(nearest, _models.LastDepth);
            }

            return depth <= nearest;
        }

        /// <summary>The vehicle the person of <paramref name="pick"/> rides, or none (not a rider, or no person).</summary>
        public EntityId RiderVehicle(in PickResult pick)
        {
            if (!pick.HasUnit || World == null || !World.Entities.Units.TryRead(pick.Unit, out int slot))
            {
                return EntityId.None;
            }

            EntityId inside = World.Entities.Units.Read(slot).Inside;
            return inside.Kind == EntityKind.Vehicle ? inside : EntityId.None;
        }

        /// <inheritdoc />
        public bool TryGround(Vector2 screen, out WorldCoord ground)
        {
            if (screen == _pointer && _groundDone)
            {
                ground = _ground;
                return _hasGround;
            }

            bool hit = PickGround(screen, out ground, out float depth);
            if (screen == _pointer)
            {
                _groundDone = true;
                _hasGround = hit;
                _ground = ground;
                _groundDepth = depth;
            }

            return hit;
        }

        /// <inheritdoc />
        public bool TryGroundDepth(Vector2 screen, out float depth)
        {
            if (screen == _pointer && _groundDone)
            {
                depth = _groundDepth;
                return _hasGround;
            }

            return PickGround(screen, out _, out depth);
        }

        // The deepest pick at screen: the ground there plus the margin (the pointer's is this frame's).
        private float MaxDepthAt(Vector2 screen) =>
            PointerOcclusion.MaxDepth(TryGroundDepth(screen, out float depth), depth);

        /// <summary>Whether the local player sees what stands at <paramref name="at"/> now (F13.12: no fog over it).</summary>
        public bool IsGroundShown(WorldCoord at) => Shown(TribeId.Neutral, at);

        // F13.12: whether the local tribe is shown a thing of `owner` at `at` now (its own always). A spectator sees all.
        private bool Shown(TribeId owner, WorldCoord at)
        {
            Populous.Simulation.Visibility.IVisibilityView fog = World?.Visibility;
            if (SeesAll || fog == null || !fog.Enabled || (owner == Tribe && !owner.IsNeutral))
            {
                return true;
            }

            return fog.IsShown(Tribe, World.Map.Metrics.CellOf(at));
        }

        // Shown, or remembered from when it was (drawn as last seen under the grey fog): what the tribe may target, as
        // VisibilityGate. Only a hover outline or popup needs it Shown: they would tell its state now.
        private bool KnownBuilding(int slot)
        {
            ref readonly BuildingData building = ref World.Entities.Buildings.Read(slot);
            return Shown(building.Owner, building.Transform.Position)
                || (World.Visibility.RememberedBuildings(Tribe)?.TryFind(World.Entities.Buildings.IdAt(slot), out _) ?? false);
        }

        private bool KnownScenery(EntityId id) => !World.Entities.Scenery.TryRead(id, out int slot)
            || Shown(TribeId.Neutral, World.Entities.Scenery.Read(slot).Transform.Position)
            || (World.Visibility.RememberedScenery(Tribe)?.TryFind(id, out _) ?? false);

        // F13.12: Shown for a drawn vehicle, building or scenery.
        private bool Shown(ModelView model)
        {
            if (model == null || World == null)
            {
                return true;
            }

            switch (model.Kind)
            {
                case EntityKind.Vehicle when World.Entities.Vehicles.TryRead(model.Id, out int v):
                    return Shown(World.Entities.Vehicles.Read(v).Owner, World.Entities.Vehicles.Read(v).Transform.Position);
                case EntityKind.Building when World.Entities.Buildings.TryRead(model.Id, out int b):
                    return Shown(World.Entities.Buildings.Read(b).Owner, World.Entities.Buildings.Read(b).Transform.Position);
                case EntityKind.Scenery when World.Entities.Scenery.TryRead(model.Id, out int c):
                    return Shown(TribeId.Neutral, World.Entities.Scenery.Read(c).Transform.Position);
                default:
                    return true;
            }
        }

        /// <inheritdoc />
        public PointerTarget TargetAt(Vector2 screen)
        {
            float maxDepth = MaxDepthAt(screen);
            if (_models != null)
            {
                _models.MaxDepth = maxDepth;
            }

            PickResult pick = screen == _pointer ? _hover : World != null && _people != null ? _people.Pick(_projector, screen, maxDepth) : PickResult.Nothing;
            if (pick.HasUnit && World != null && World.Entities.Units.TryRead(pick.Unit, out int slot)
                && Shown(pick.Owner, World.Entities.Units.Read(slot).Transform.Position))
            {
                WorldCoord position = World.Entities.Units.Read(slot).Transform.Position;
                // F11.5: an enemy person the local tribe can attack; one disguised as one of ours is not.
                if (pick.Owner != Tribe && World is Populous.Simulation.World match && Populous.Simulation.Combat.AttackTargets.IsOrderTarget(match, Tribe, pick.Unit)
                    && !Populous.Simulation.Combat.Disguise.LooksLike(in World.Entities.Units.Read(slot), Tribe))
                {
                    return PointerTarget.OnEnemyUnit(pick.Unit, position);
                }

                return PointerTarget.OnUnit(pick.Unit, pick.Owner == Tribe, World.Selection.IsSelected(pick.Unit), position);
            }

            // F12.1.3: a vehicle drawn under the pointer (its riders are people, picked above).
            ModelView vehicle = World != null && _models != null ? _models.PickVehicle(_projector, screen) : null;
            if (vehicle != null && World.Entities.Vehicles.TryRead(vehicle.Id, out int vehicleSlot)
                && Shown(World.Entities.Vehicles.Read(vehicleSlot).Owner, World.Entities.Vehicles.Read(vehicleSlot).Transform.Position))
            {
                // The driver's real tribe, as the order's own test (a disguised spy drives under another).
                bool ownRiders = World.Entities.Units.TryRead(World.Crew.Driver(vehicleSlot), out int driver)
                    && World.Entities.Units.Read(driver).Owner == Tribe;
                return PointerTarget.OnVehicle(vehicle.Id, World.Entities.Vehicles.Read(vehicleSlot).Transform.Position, ownRiders);
            }

            // F9.14: a guard post marker drawn under the pointer, nearer than any building or scenery (the original marks it
            // pickable): ON_GUARD_POST.
            CellCoord postCell;
            bool post;
            if (screen == _pointer)
            {
                post = _postHover.HasValue;
                postCell = _postHover.GetValueOrDefault();
            }
            else
            {
                post = PickPost(screen, maxDepth, float.NaN, out postCell);
            }

            if (post && World != null)
            {
                return PointerTarget.OnGuardPost(World.Map.Metrics.CellCenter(postCell));
            }

            // A tree or pile on screen (its model, canopy included): the original picks the object drawn under the pointer,
            // not the ground behind it.
            ModelView model = World != null && _models != null ? _models.PickScenery(_projector, screen) : null;
            if (model != null && model.Kind == EntityKind.Scenery && !KnownScenery(model.Id))
            {
                model = null; // F13.12: under the fog
            }

            // F10.7: a worship site drawn under the pointer (stone head, totem, obelisk, gargoyle).
            if (model != null && model.Kind == EntityKind.Scenery && World.Entities.Scenery.TryRead(model.Id, out int siteSlot)
                && (World.Definitions.Scenery(World.Entities.Scenery.Read(siteSlot).Definition).Roles & Populous.Data.Definitions.SceneryRoles.WorshipSite) != 0
                && Worshippable(model.Id))
            {
                return PointerTarget.OnWorshipSite(model.Id, World.Entities.Scenery.Read(siteSlot).Transform.Position);
            }
            if (model != null && Populous.Presentation.Models.WoodSourcePicker.IsWoodSource(World, model.Id, out WorldCoord sourceAt))
            {
                return PointerTarget.OnWoodSource(model.Id, sourceAt);
            }

            bool hasGround = TryGround(screen, out WorldCoord ground);

            // F9 review: a building drawn under the pointer (its outline) wins over the ground behind it, as in the original;
            // else the building whose footprint holds the ground cell.
            int site = -1;
            ModelView drawn = World != null && _models != null ? _models.Pick(_projector, screen) : null;
            if (drawn != null && drawn.Kind == EntityKind.Building && World.Entities.Buildings.TryRead(drawn.Id, out int drawnSlot)
                && KnownBuilding(drawnSlot))
            {
                site = drawnSlot;
                if (!hasGround)
                {
                    ground = World.Entities.Buildings.Read(drawnSlot).Transform.Position;
                    hasGround = true;
                }
            }

            if (!hasGround)
            {
                return PointerTarget.Nothing;
            }

            // F9.7: an own plan or building under construction under the pointer (its footprint's body); F9.11: an own building
            // in dismantle mode too (the build order the click gives becomes a dismantle order in the simulation).
            if (World != null && (site >= 0 || World.Footprints.TryGetBuilding(World.Map.Metrics.CellOf(ground), out site))
                && KnownBuilding(site))
            {
                ref readonly Populous.Simulation.Entities.BuildingData building = ref World.Entities.Buildings.Read(site);
                if (building.Owner == Tribe && (building.DismantleMode || Populous.Simulation.Buildings.BuildingRepair.IsSite(World.Definitions, in building)))
                {
                    return PointerTarget.OnBuildSite(World.Entities.Buildings.IdAt(site), ground);
                }

                // F10.7: a worship-site building (the vault of knowledge) is worshipped at, whoever owns it.
                if (World.Definitions.Building(building.Definition).Definition.Has(Populous.Data.Definitions.BuildingRoles.WorshipSite)
                    && building.Phase == Populous.Simulation.Entities.BuildingPhase.Active && Worshippable(World.Entities.Buildings.IdAt(site)))
                {
                    return PointerTarget.OnWorshipSite(World.Entities.Buildings.IdAt(site), ground);
                }

                // F11.5: an enemy building standing or going up: the selection attacks it.
                if (World is Populous.Simulation.World live && Populous.Simulation.Combat.AttackTargets.IsBuildingTarget(live, Tribe, World.Entities.Buildings.IdAt(site)))
                {
                    return PointerTarget.OnEnemyBuilding(World.Entities.Buildings.IdAt(site), ground);
                }

                // F9.9: an own finished building with a room (hut, tower): the selection goes in.
                if (building.Owner == Tribe && building.Phase == Populous.Simulation.Entities.BuildingPhase.Active
                    && World.Definitions.Building(building.Definition).Room > 0)
                {
                    return PointerTarget.OnEnterable(World.Entities.Buildings.IdAt(site), ground);
                }
            }

            if (World != null && Populous.Presentation.Models.WoodSourcePicker.TryFind(World, ground, out EntityId source, out WorldCoord at) && KnownScenery(source))
            {
                return PointerTarget.OnWoodSource(source, at);
            }

            // ON_GUARD_POST: a marker on the cell under the pointer; the selection guards it.
            if (World != null && GuardPosts != null && GuardPosts.Has(World.Map.Metrics.CellOf(ground)))
            {
                return PointerTarget.OnGuardPost(World.Map.Metrics.CellCenter(World.Map.Metrics.CellOf(ground)));
            }

            return PointerTarget.OnGround(ground);
        }

        /// <inheritdoc />
        public int CollectSameType(EntityId unit, EntityId[] into)
        {
            if (World == null || _people == null || !World.Entities.Units.TryRead(unit, out int slot))
            {
                return 0;
            }

            DefinitionIndex definition = World.Entities.Units.Read(slot).Definition;
            return _people.CollectVisible(_projector, Tribe, definition, into, this);
        }

        private bool PickGround(Vector2 screen, out WorldCoord ground, out float depth)
        {
            ground = default;
            depth = float.PositiveInfinity;
            if (Picker == null || _terrain == null || _terrain.Grid == null)
            {
                return false;
            }

            Picker.Swell = _terrain.Swell;
            Picker.WaterStep = _terrain.WaterStep;
            Picker.WaterFraction = _terrain.WaterFraction;
            Transform eye = _camera.transform;
            Ray ray = _camera.ScreenPointToRay(screen);
            if (!Picker.TryPick(ray, _terrain.Focus, _terrain.Curvature, _terrain.ViewDisc, eye.right, eye.up, eye.forward,
                PickDistanceCells, out ground, out _, out Vector3 drawn))
            {
                return false;
            }

            // The same depth as the pickers' (clip w = distance along the camera's forward axis).
            if (!_projector.TryProject(drawn, out _, out depth))
            {
                depth = Vector3.Dot(drawn - eye.position, eye.forward);
            }

            return true;
        }
    }
}
