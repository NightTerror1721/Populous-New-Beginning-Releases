using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Definitions
{
    /// <summary>
    /// The definitions of a match as dense tables: index = position in <see cref="GameDefinitions"/> (file order), stats
    /// already in ticks and sub-units (plan F5, D9). Entity structs store a <see cref="DefinitionIndex"/>; presentation
    /// maps it back to the string id for its appearance catalogs. Built once per match; lookups by index are O(1) and
    /// allocation-free; lookups by id are for match creation, commands and tools.
    /// </summary>
    public sealed class MatchDefinitions
    {
        private readonly UnitStats[] _units;
        private readonly BuildingStats[] _buildings;
        private readonly SceneryStats[] _scenery;
        private readonly Dictionary<string, int> _unitIndex;
        private readonly Dictionary<string, int> _buildingIndex;
        private readonly Dictionary<string, int> _sceneryIndex;
        private readonly MovementStats[] _unitMovement;
        private readonly VehicleStats[] _vehicles;
        private readonly Dictionary<string, int> _vehicleIndex;

        /// <summary>The tables of <paramref name="definitions"/> for a match running at <paramref name="rate"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="definitions"/> is null.</exception>
        /// <exception cref="ArgumentException">An invalid rate, or more than 65,536 definitions of one kind.</exception>
        public MatchDefinitions(GameDefinitions definitions, TickRate rate, Pieces.PieceRegistry pieces = null,
            Populous.Data.Looks.MatchTribeLooks tribeLooks = null)
        {
            Source = definitions ?? throw new ArgumentNullException(nameof(definitions));
            Looks = tribeLooks ?? Populous.Data.Looks.MatchTribeLooks.Classic;
            Content = Pieces.PieceContent.Compile(definitions, pieces);
            if (!rate.IsValid)
            {
                throw new ArgumentException("the tick rate is not valid", nameof(rate));
            }

            var converter = new TickConverter(definitions.TimeBase, rate);
            _units = new UnitStats[Check(definitions.Units.Count, "units")];
            _unitIndex = new Dictionary<string, int>(_units.Length, StringComparer.Ordinal);
            for (int i = 0; i < _units.Length; i++)
            {
                UnitDefinition unit = definitions.Units[i];
                _units[i] = new UnitStats(unit.Id, unit.Role, unit.Life, converter.SpeedToSubUnitsPerTick(unit.Speed), unit.MeleeDamage,
                    unit.Selectable, unit.WoodCarry, unit.ChopTurns, unit.PopulationWeight, unit.Combat);
                _unitIndex.Add(unit.Id, i);
            }

            _unitMovement = new MovementStats[_units.Length];
            for (int i = 0; i < _units.Length; i++)
            {
                UnitDefinition unit = definitions.Units[i];
                _unitMovement[i] = Movement(definitions, unit.Movement, unit.Speed, converter, unit.Arrival);
            }

            _vehicles = new VehicleStats[Check(definitions.Vehicles.Count, "vehicles")];
            _vehicleIndex = new Dictionary<string, int>(_vehicles.Length, StringComparer.Ordinal);
            for (int i = 0; i < _vehicles.Length; i++)
            {
                VehicleDefinition vehicle = definitions.Vehicles[i];
                _vehicles[i] = new VehicleStats(vehicle, Movement(definitions, vehicle.Movement, vehicle.Speed, converter, ArrivalNames.Parse(vehicle.Arrival)),
                    converter.DurationToTicks(vehicle.Life));
                _vehicleIndex.Add(vehicle.Id, i);
            }

            Converter = converter;
            _buildings = new BuildingStats[Check(definitions.Buildings.Count, "buildings")];
            _buildingIndex = new Dictionary<string, int>(_buildings.Length, StringComparer.Ordinal);
            var footprints = new Dictionary<string, FootprintStats>(definitions.Footprints.Count, StringComparer.Ordinal);
            foreach (FootprintDefinition footprint in definitions.Footprints)
            {
                var stats = new FootprintStats(footprint);
                footprints.Add(footprint.Id, stats);
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    LargestFootprintRadius = Math.Max(LargestFootprintRadius, stats.RadiusCells(quarter));
                }
            }

            var upgradeStages = new HashSet<string>(StringComparer.Ordinal);
            foreach (BuildingDefinition building in definitions.Buildings)
            {
                if (building.UpgradeTo != null)
                {
                    upgradeStages.Add(building.UpgradeTo);
                }
            }

            for (int i = 0; i < _buildings.Length; i++)
            {
                BuildingDefinition building = definitions.Buildings[i];
                var looks = new FootprintStats[building.LookFootprints.Count];
                for (int l = 0; l < looks.Length; l++)
                {
                    looks[l] = footprints[building.LookFootprints[l]];
                }

                _buildings[i] = new BuildingStats(building, footprints[building.Footprint], upgradeStages.Contains(building.Id), looks);
                _buildingIndex.Add(building.Id, i);
            }

            _scenery = new SceneryStats[Check(definitions.Scenery.Count, "scenery")];
            _sceneryIndex = new Dictionary<string, int>(_scenery.Length, StringComparer.Ordinal);
            for (int i = 0; i < _scenery.Length; i++)
            {
                SceneryDefinition item = definitions.Scenery[i];
                _scenery[i] = new SceneryStats(item.Id, item.WoodUnits, item.WoodGrowth, item.DormantTurns, item.Roles, item.MapShadow, item.Worship, item.Height);
                _sceneryIndex.Add(item.Id, i);
            }
        }

        /// <summary>
        /// The tribes' looks of the match (plan F19.4): the simulation reads only their building styles, which pick the layer
        /// of the building models (attach points, flying faces). <see cref="Populous.Data.Looks.MatchTribeLooks.Classic"/> by default.
        /// </summary>
        public Populous.Data.Looks.MatchTribeLooks Looks { get; }

        /// <summary>Layer (0 … 3) of the models an owner's buildings use (its building style; neutral 0).</summary>
        public int BuildingLayerOf(TribeId owner) => Looks.BuildingLayerOf(owner);

        /// <summary>The definitions the tables were built from.</summary>
        public GameDefinitions Source { get; }

        /// <summary>The content made of pieces, compiled (plan F10.1): effects, statuses, spells' references, tables.</summary>
        public Pieces.PieceContent Content { get; }

        /// <summary>The global rules.</summary>
        public GameRules Rules => Source.Rules;

        /// <summary>Number of unit definitions.</summary>
        public int UnitCount => _units.Length;

        /// <summary>Number of building definitions.</summary>
        public int BuildingCount => _buildings.Length;

        /// <summary>The most cells a footprint reaches from its anchor (<see cref="FootprintStats.RadiusCells"/>).</summary>
        public int LargestFootprintRadius { get; }

        /// <summary>Number of scenery definitions.</summary>
        public int SceneryCount => _scenery.Length;

        /// <summary>The stats of a unit definition (an index outside the table throws <see cref="IndexOutOfRangeException"/>).</summary>
        public ref readonly UnitStats Unit(DefinitionIndex index) => ref _units[index.Value];

        /// <summary>The stats of a building definition.</summary>
        public ref readonly BuildingStats Building(DefinitionIndex index) => ref _buildings[index.Value];

        /// <summary>The stats of a scenery definition.</summary>
        public ref readonly SceneryStats Scenery(DefinitionIndex index) => ref _scenery[index.Value];

        /// <summary>The index of the unit definition <paramref name="id"/>.</summary>
        public bool TryFindUnit(string id, out DefinitionIndex index) => TryFind(_unitIndex, id, out index);

        /// <summary>The index of the building definition <paramref name="id"/>.</summary>
        public bool TryFindBuilding(string id, out DefinitionIndex index) => TryFind(_buildingIndex, id, out index);

        /// <summary>The index of the scenery definition <paramref name="id"/>.</summary>
        public bool TryFindScenery(string id, out DefinitionIndex index) => TryFind(_sceneryIndex, id, out index);

        /// <summary>Time conversion of these definitions (per-turn values to ticks).</summary>
        public TickConverter Converter { get; }

        /// <summary>Number of vehicle definitions.</summary>
        public int VehicleCount => _vehicles.Length;

        /// <summary>How a unit moves.</summary>
        public MovementStats UnitMovement(DefinitionIndex index) => _unitMovement[index.Value];

        /// <summary>A vehicle's stats.</summary>
        public ref readonly VehicleStats Vehicle(DefinitionIndex index) => ref _vehicles[index.Value];

        /// <summary>Index of a vehicle definition.</summary>
        public bool TryFindVehicle(string id, out DefinitionIndex index) => TryFind(_vehicleIndex, id, out index);

        private static MovementStats Movement(GameDefinitions definitions, string profileId, int speed, in TickConverter converter, ArrivalRule arrival)
        {
            definitions.TryGetMovementProfile(profileId, out MovementProfile profile);
            int layer = profile.Layer == null ? -1 : definitions.Navigation.IndexOf(profile.Layer);
            return new MovementStats(profile, layer, speed, definitions.Rules.WalkableHeightStep, converter, arrival);
        }

        private static bool TryFind(Dictionary<string, int> byId, string id, out DefinitionIndex index)
        {
            if (id != null && byId.TryGetValue(id, out int value))
            {
                index = DefinitionIndex.FromInt(value);
                return true;
            }
            index = default;
            return false;
        }

        private static int Check(int count, string what)
        {
            if (count > DefinitionIndex.MaxValue + 1)
            {
                throw new ArgumentException("a match supports at most 65,536 " + what + " definitions, got " + count);
            }
            return count;
        }
    }
}
