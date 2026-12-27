using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Every definition of the game: units, buildings, spells, scenery and the global rules. Ids are unique within
    /// each collection and the lists keep their order (the order of the file), so the content is deterministic.
    /// New content (units, spells, buildings the original never had) is added as data.
    /// </summary>
    public sealed class GameDefinitions
    {
        private readonly UnitDefinition[] _units;
        private readonly BuildingDefinition[] _buildings;
        private readonly SpellDefinition[] _spells;
        private readonly SceneryDefinition[] _scenery;
        private readonly Dictionary<string, UnitDefinition> _unitsById;
        private readonly Dictionary<string, BuildingDefinition> _buildingsById;
        private readonly Dictionary<string, SpellDefinition> _spellsById;
        private readonly Dictionary<string, SceneryDefinition> _sceneryById;
        private readonly MovementProfile[] _profiles;
        private readonly Dictionary<string, MovementProfile> _profilesById;
        private readonly VehicleDefinition[] _vehicles;
        private readonly Dictionary<string, VehicleDefinition> _vehiclesById;
        private readonly FootprintDefinition[] _footprints;
        private readonly Dictionary<string, FootprintDefinition> _footprintsById;
        private readonly EffectDefinition[] _effects;
        private readonly Dictionary<string, EffectDefinition> _effectsById;
        private readonly StatusDefinition[] _statuses;
        private readonly Dictionary<string, StatusDefinition> _statusesById;
        private readonly ProjectileDefinition[] _projectiles;
        private readonly Dictionary<string, ProjectileDefinition> _projectilesById;
        private readonly DeathDefinition[] _deaths;
        private readonly Dictionary<string, DeathDefinition> _deathsById;

        /// <summary>The definitions (<paramref name="navigation"/> null = <see cref="NavigationRules.Default"/>, <paramref name="economy"/> null = <see cref="EconomyRules.Original"/>).</summary>
        /// <exception cref="ArgumentException">Invalid time base, missing rules, a null entry, an id listed twice, or a building whose footprint or upgrade is not defined.</exception>
        public GameDefinitions(TimeBase timeBase, GameRules rules, IReadOnlyList<UnitDefinition> units,
            IReadOnlyList<BuildingDefinition> buildings, IReadOnlyList<SpellDefinition> spells, IReadOnlyList<SceneryDefinition> scenery,
            NavigationRules navigation = null, IReadOnlyList<MovementProfile> movementProfiles = null,
            IReadOnlyList<VehicleDefinition> vehicles = null, VehicleMotionRules vehicleMotion = null,
            ArrivalRules arrival = null, AvoidanceRules avoidance = null, BehaviourRules behaviour = null,
            IReadOnlyList<FootprintDefinition> footprints = null, EconomyRules economy = null, IReadOnlyList<EffectDefinition> effects = null,
            IReadOnlyList<StatusDefinition> statuses = null, IReadOnlyList<ProjectileDefinition> projectiles = null,
            IReadOnlyList<DeathDefinition> deaths = null, SpellRules spellRules = null, VehicleRules vehicleRules = null,
            AiTraitsTable ai = null, ArmageddonRules armageddon = null)
        {
            Ai = ai ?? AiTraitsTable.Empty;
            Armageddon = armageddon ?? ArmageddonRules.Original;
            SpellRules = spellRules ?? SpellRules.Original;
            VehicleRules = vehicleRules ?? VehicleRules.Original;
            if (!timeBase.IsValid)
            {
                throw new ArgumentException("definitions need a time base", nameof(timeBase));
            }

            TimeBase = timeBase;
            Rules = rules ?? throw new ArgumentException("definitions need rules", nameof(rules));
            Navigation = navigation ?? NavigationRules.Default;
            _units = Copy(units, u => u.Id, "unit", out _unitsById);
            _buildings = Copy(buildings, b => b.Id, "building", out _buildingsById);
            _spells = Copy(spells, s => s.Id, "spell", out _spellsById);
            _scenery = Copy(scenery, s => s.Id, "scenery", out _sceneryById);
            _profiles = Copy(movementProfiles ?? MovementDefaults.Profiles, p => p.Id, "movement profile", out _profilesById);
            _vehicles = Copy(vehicles ?? MovementDefaults.Vehicles, v => v.Id, "vehicle", out _vehiclesById);
            VehicleMotion = vehicleMotion ?? VehicleMotionRules.Original;
            Arrival = arrival ?? ArrivalRules.Original;
            Avoidance = avoidance ?? AvoidanceRules.Original;
            Behaviour = behaviour ?? BehaviourRules.Original;
            Economy = economy ?? EconomyRules.Original;
            _footprints = Copy(footprints, f => f.Id, "footprint", out _footprintsById);
            _effects = Copy(effects, e => e.Id, "effect", out _effectsById);
            _statuses = Copy(statuses, e => e.Id, "status", out _statusesById);
            _projectiles = Copy(projectiles, e => e.Id, "projectile", out _projectilesById);
            _deaths = Copy(deaths, e => e.Id, "death", out _deathsById);
            foreach (BuildingDefinition building in _buildings)
            {
                if (!_footprintsById.ContainsKey(building.Footprint))
                {
                    throw new ArgumentException("building \"" + building.Id + "\": no footprint \"" + building.Footprint + "\"");
                }

                foreach (string look in building.LookFootprints)
                {
                    if (!_footprintsById.ContainsKey(look))
                    {
                        throw new ArgumentException("building \"" + building.Id + "\": no look footprint \"" + look + "\"");
                    }
                }

                if (building.UpgradeTo != null && !_buildingsById.ContainsKey(building.UpgradeTo))
                {
                    throw new ArgumentException("building \"" + building.Id + "\": no building \"" + building.UpgradeTo + "\" to upgrade into");
                }
            }

            foreach (MovementProfile profile in _profiles)
            {
                if (profile.Layer != null && Navigation.IndexOf(profile.Layer) < 0)
                {
                    throw new ArgumentException("movement profile \"" + profile.Id + "\": no navigation layer \"" + profile.Layer + "\"");
                }

                if (profile.Layer != null)
                {
                    NavMedium medium = Navigation.Layers[Navigation.IndexOf(profile.Layer)].Medium;
                    if ((profile.Domain == MovementDomain.Land) != (medium == NavMedium.Land))
                    {
                        throw new ArgumentException("movement profile \"" + profile.Id + "\": a " + profile.Domain + " profile on a " + medium + " layer");
                    }
                }
            }

            foreach (UnitDefinition unit in _units)
            {
                if (!_profilesById.ContainsKey(unit.Movement))
                {
                    throw new ArgumentException("unit \"" + unit.Id + "\": no movement profile \"" + unit.Movement + "\"");
                }

                bool cellRule = unit.Arrival == ArrivalRule.SharedCell || unit.Arrival == ArrivalRule.OwnCellCentre;
                if (cellRule && _profilesById[unit.Movement].Domain != MovementDomain.Land)
                {
                    throw new ArgumentException("unit \"" + unit.Id + "\": a cell arrival rule needs a land profile");
                }
            }

            foreach (VehicleDefinition vehicle in _vehicles)
            {
                if (!_profilesById.ContainsKey(vehicle.Movement))
                {
                    throw new ArgumentException("vehicle \"" + vehicle.Id + "\": no movement profile \"" + vehicle.Movement + "\"");
                }

                if (vehicle.Capacity > VehicleRules.MaxSeats)
                {
                    throw new ArgumentException("vehicle \"" + vehicle.Id + "\": capacity " + vehicle.Capacity + " over vehicleRules.maxSeats "
                        + VehicleRules.MaxSeats);
                }
            }
        }

        /// <summary>Time units per second of every time and speed in these definitions.</summary>
        public TimeBase TimeBase { get; }

        /// <summary>Global rules.</summary>
        public GameRules Rules { get; }

        /// <summary>Navigation layers and limits (plan F7; the original's two layers when the file has none).</summary>
        public NavigationRules Navigation { get; }

        /// <summary>Movement profiles in file order (plan F7.7; the original's when the file has none).</summary>
        public IReadOnlyList<MovementProfile> MovementProfiles => _profiles;

        /// <summary>Vehicles in file order (plan F7.7).</summary>
        public IReadOnlyList<VehicleDefinition> Vehicles => _vehicles;

        /// <summary>Vehicle arrival and idle rules (plan F7.11, F7.12).</summary>
        public VehicleMotionRules VehicleMotion { get; }

        /// <summary>Arrival numbers (plan F7.11).</summary>
        public ArrivalRules Arrival { get; }

        /// <summary>Avoidance and group numbers (plan F7.14).</summary>
        public AvoidanceRules Avoidance { get; }

        /// <summary>Unit behaviour numbers: order queues, search budget (plan F8).</summary>
        public BehaviourRules Behaviour { get; }

        /// <summary>Economy numbers: placement, huts, reincarnation sites (plan F9, D4).</summary>
        public EconomyRules Economy { get; }

        /// <summary>Footprints in file order (plan F9, D1).</summary>
        public IReadOnlyList<FootprintDefinition> Footprints => _footprints;

        /// <summary>Looks a footprint up.</summary>
        public bool TryGetFootprint(string id, out FootprintDefinition definition) => TryGet(_footprintsById, id, out definition);

        /// <summary>Looks a movement profile up.</summary>
        public bool TryGetMovementProfile(string id, out MovementProfile profile) => TryGet(_profilesById, id, out profile);

        /// <summary>Looks a vehicle up.</summary>
        public bool TryGetVehicle(string id, out VehicleDefinition definition) => TryGet(_vehiclesById, id, out definition);

        /// <summary>Casting, charging and shaman life numbers (plan F10.8–F10.11).</summary>
        public SpellRules SpellRules { get; }

        /// <summary>Armageddon's rules (plan F11.5; <c>armageddon</c>).</summary>
        public ArmageddonRules Armageddon { get; }

        /// <summary>The numbers every vehicle shares (plan F12.1.1; the original's when the file has none).</summary>
        public VehicleRules VehicleRules { get; }

        /// <summary>The <c>ai</c> blocks of the units, buildings, spells and vehicles (plan F15.3; empty when the file has none).</summary>
        public AiTraitsTable Ai { get; }

        /// <summary>Effects in file order (plan F10.2).</summary>
        public IReadOnlyList<EffectDefinition> Effects => _effects;

        /// <summary>Statuses in file order (plan F10.4).</summary>
        public IReadOnlyList<StatusDefinition> Statuses => _statuses;

        /// <summary>Projectiles in file order (plan F10.11).</summary>
        public IReadOnlyList<ProjectileDefinition> Projectiles => _projectiles;

        /// <summary>Deaths in file order (plan F10.5).</summary>
        public IReadOnlyList<DeathDefinition> Deaths => _deaths;

        /// <summary>Looks an effect up.</summary>
        public bool TryGetEffect(string id, out EffectDefinition definition) => TryGet(_effectsById, id, out definition);

        /// <summary>Looks a status up.</summary>
        public bool TryGetStatus(string id, out StatusDefinition definition) => TryGet(_statusesById, id, out definition);

        /// <summary>Looks a projectile up.</summary>
        public bool TryGetProjectile(string id, out ProjectileDefinition definition) => TryGet(_projectilesById, id, out definition);

        /// <summary>Looks a death up.</summary>
        public bool TryGetDeath(string id, out DeathDefinition definition) => TryGet(_deathsById, id, out definition);

        /// <summary>Units in file order.</summary>
        public IReadOnlyList<UnitDefinition> Units => _units;

        /// <summary>Buildings in file order.</summary>
        public IReadOnlyList<BuildingDefinition> Buildings => _buildings;

        /// <summary>Spells in file order.</summary>
        public IReadOnlyList<SpellDefinition> Spells => _spells;

        /// <summary>Scenery in file order.</summary>
        public IReadOnlyList<SceneryDefinition> Scenery => _scenery;

        /// <summary>
        /// These definitions with the footprints, model faces and attach points of <paramref name="geometry"/> (plan F18.5.3: they
        /// come from the player's copy, everything else from us). A building or footprint it lacks keeps its own.
        /// </summary>
        public GameDefinitions WithGeometryOf(GameDefinitions geometry)
        {
            if (geometry == null)
            {
                throw new ArgumentNullException(nameof(geometry));
            }

            var buildings = new BuildingDefinition[_buildings.Length];
            for (int i = 0; i < buildings.Length; i++)
            {
                buildings[i] = geometry.TryGetBuilding(_buildings[i].Id, out BuildingDefinition other) ? _buildings[i].WithGeometryOf(other) : _buildings[i];
            }

            var footprints = new FootprintDefinition[_footprints.Length];
            for (int i = 0; i < footprints.Length; i++)
            {
                footprints[i] = geometry.TryGetFootprint(_footprints[i].Id, out FootprintDefinition other) ? other : _footprints[i];
            }

            return new GameDefinitions(TimeBase, Rules, _units, buildings, _spells, _scenery, Navigation, _profiles, _vehicles, VehicleMotion, Arrival,
                Avoidance, Behaviour, footprints, Economy, _effects, _statuses, _projectiles, _deaths, SpellRules, VehicleRules, Ai, Armageddon);
        }

        /// <summary>Looks a unit up.</summary>
        public bool TryGetUnit(string id, out UnitDefinition definition) => TryGet(_unitsById, id, out definition);

        /// <summary>Looks a building up.</summary>
        public bool TryGetBuilding(string id, out BuildingDefinition definition) => TryGet(_buildingsById, id, out definition);

        /// <summary>Looks a spell up.</summary>
        public bool TryGetSpell(string id, out SpellDefinition definition) => TryGet(_spellsById, id, out definition);

        /// <summary>Looks a scenery kind up.</summary>
        public bool TryGetScenery(string id, out SceneryDefinition definition) => TryGet(_sceneryById, id, out definition);

        private static bool TryGet<T>(Dictionary<string, T> byId, string id, out T definition)
            where T : class
        {
            if (id != null && byId.TryGetValue(id, out definition))
            {
                return true;
            }

            definition = null;
            return false;
        }

        private static T[] Copy<T>(IReadOnlyList<T> items, Func<T, string> idOf, string what, out Dictionary<string, T> byId)
            where T : class
        {
            var copy = new T[items?.Count ?? 0];
            byId = new Dictionary<string, T>(copy.Length, StringComparer.Ordinal);
            for (int i = 0; i < copy.Length; i++)
            {
                T item = items[i] ?? throw new ArgumentException(what + " " + i + " is null");
                string id = idOf(item);
                if (byId.ContainsKey(id))
                {
                    throw new ArgumentException(what + " \"" + id + "\" is listed twice");
                }

                byId.Add(id, item);
                copy[i] = item;
            }

            return copy;
        }
    }
}
