using System;
using System.Globalization;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Entities;
using QFSW.QC;
using ILog = Populous.Core.Diagnostics.ILog;

namespace Populous.DevConsole.Entities
{
    /// <summary>
    /// The entities' developer console commands (plan F5.10), like <see cref="Simulation.SimulationConsoleCommands"/>: reads
    /// go to the world's view, the walk goes to the <see cref="ICommandSink"/> as a cheat command.
    /// </summary>
    public sealed class EntityConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ILog _log;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, sent for the tribe of <paramref name="local"/> (null: tribe 1).</summary>
        public EntityConsoleCommands(ICommandSink sink, IWorldView world, ILog log, ConsoleTribe local = null)
        {
            _local = local;
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        private CommandOrigin Origin => new CommandOrigin(_local?.Tribe ?? TribeId.FromRaw(1), CommandSource.DevConsole);

        /// <summary>The match's game definitions, read by <see cref="Suggestions.DefinitionIdSuggestor"/> (null: none loaded).</summary>
        public Populous.Data.Definitions.GameDefinitions Definitions => _world.Definitions?.Source;

        /// <summary>Live entities per kind.</summary>
        [Command("entity.count", "Live units, buildings and scenery", MonoTargetType.Registry)]
        public string Count()
        {
            IEntityView entities = _world.Entities;
            return "units " + entities.Units.Count.ToString(CultureInfo.InvariantCulture)
                + ", buildings " + entities.Buildings.Count.ToString(CultureInfo.InvariantCulture)
                + ", scenery " + entities.Scenery.Count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Every unit of a tribe walks straight to the centre of a cell (a cheat, ignores the terrain).</summary>
        [Command("entity.walk", "Units of a tribe (1-8) walk straight to the centre of cell x, z (cheat)", MonoTargetType.Registry)]
        public string Walk(int tribe, int cellX, int cellZ)
        {
            WorldCoord destination = CellCentre(cellX, cellZ);
            bool submitted = _sink.Submit(new DebugWalkCommand(tribe, destination), Origin);
            string message = "walk tribe " + tribe.ToString(CultureInfo.InvariantCulture) + " to cell "
                + cellX.ToString(CultureInfo.InvariantCulture) + ", " + cellZ.ToString(CultureInfo.InvariantCulture)
                + (submitted ? ": submitted" : ": not submitted");
            _log.Info(LogCategories.Simulation, "Console: " + message);
            return message;
        }

        /// <summary>Creates a unit (a cheat).</summary>
        [Command("entity.spawn.unit", "Create a unit: definition id, tribe 0-8, cell x, z (cheat)", MonoTargetType.Registry)]
        public string SpawnUnit([Suggestions.DefinitionIds("unit")] string definition, [QFSW.QC.Suggestors.Tags.Suggestions(1, 2, 3, 4)] int tribe, int cellX, int cellZ) =>
            Spawn("unit", definition, tribe, cellX, cellZ);

        /// <summary>Creates a vehicle (a cheat).</summary>
        [Command("entity.spawn.vehicle", "Create a vehicle: definition id, tribe 0-8, cell x, z (cheat)", MonoTargetType.Registry)]
        public string SpawnVehicle([Suggestions.DefinitionIds("vehicle")] string definition, [QFSW.QC.Suggestors.Tags.Suggestions(1, 2, 3, 4)] int tribe, int cellX, int cellZ) =>
            Spawn("vehicle", definition, tribe, cellX, cellZ);

        /// <summary>Creates a building (a cheat).</summary>
        [Command("entity.spawn.building", "Create a building: definition id, tribe 0-8, cell x, z (cheat)", MonoTargetType.Registry)]
        public string SpawnBuilding([Suggestions.DefinitionIds("building")] string definition, [QFSW.QC.Suggestors.Tags.Suggestions(1, 2, 3, 4)] int tribe, int cellX, int cellZ) =>
            Spawn("building", definition, tribe, cellX, cellZ);

        /// <summary>Creates scenery (a cheat).</summary>
        [Command("entity.spawn.scenery", "Create scenery: definition id, tribe 0-8 (0 neutral), cell x, z (cheat)", MonoTargetType.Registry)]
        public string SpawnScenery([Suggestions.DefinitionIds("scenery")] string definition, [QFSW.QC.Suggestors.Tags.Suggestions(0)] int tribe, int cellX, int cellZ) =>
            Spawn("scenery", definition, tribe, cellX, cellZ);

        private string Spawn(string kind, string definition, int tribe, int cellX, int cellZ)
        {
            Populous.Simulation.Definitions.MatchDefinitions definitions = _world.Definitions;
            EntityKind entityKind;
            DefinitionIndex index;
            bool found;
            switch (kind)
            {
                case "unit":
                    entityKind = EntityKind.Unit;
                    found = definitions.TryFindUnit(definition, out index);
                    break;
                case "vehicle":
                    entityKind = EntityKind.Vehicle;
                    found = definitions.TryFindVehicle(definition, out index);
                    break;
                case "building":
                    entityKind = EntityKind.Building;
                    found = definitions.TryFindBuilding(definition, out index);
                    break;
                case "scenery":
                    entityKind = EntityKind.Scenery;
                    found = definitions.TryFindScenery(definition, out index);
                    break;
                default:
                    return "unknown kind \"" + kind + "\" (unit, vehicle, building, scenery)";
            }

            if (!found)
            {
                return "no " + kind + " \"" + definition + "\"";
            }

            bool submitted = _sink.Submit(new DebugSpawnCommand(entityKind, index, tribe, CellCentre(cellX, cellZ)), Origin);
            return "spawn " + kind + " " + definition + " at cell " + cellX.ToString(CultureInfo.InvariantCulture) + ", "
                + cellZ.ToString(CultureInfo.InvariantCulture) + (submitted ? ": submitted" : ": not submitted");
        }

        /// <summary>Pushes a mover (a cheat; plan F7.13).</summary>
        [Command("debug.push", "Push a unit or vehicle (raw id) by vx, vy, vz world units per turn (cheat)", MonoTargetType.Registry)]
        public string Push(ulong rawId, int vx, int vy, int vz)
        {
            if (!EntityId.TryFromRaw(rawId, out EntityId id) || id == EntityId.None)
            {
                return "not an entity id: " + rawId.ToString(CultureInfo.InvariantCulture);
            }

            bool submitted = _sink.Submit(new DebugPushCommand(id, vx, vy, vz), Origin);
            return "push " + id + (submitted ? ": submitted" : ": not submitted");
        }

        /// <summary>What an entity id points at.</summary>
        [Command("entity.info", "Kind, owner, position and state of an entity (raw id)", MonoTargetType.Registry)]
        public string Info(ulong rawId)
        {
            if (!EntityId.TryFromRaw(rawId, out EntityId id) || id == EntityId.None)
            {
                return "not an entity id: " + rawId.ToString(CultureInfo.InvariantCulture);
            }

            IEntityView entities = _world.Entities;
            if (!entities.IsAlive(id))
            {
                return id + ": not alive";
            }

            switch (id.Kind)
            {
                case EntityKind.Unit:
                    entities.Units.TryRead(id, out int unitSlot);
                    ref readonly UnitData unit = ref entities.Units.Read(unitSlot);
                    return id + ": unit, owner " + unit.Owner + ", at " + Where(unit.Transform) + ", " + unit.Pose
                        + ", health " + unit.Health.ToString(CultureInfo.InvariantCulture);
                case EntityKind.Building:
                    entities.Buildings.TryRead(id, out int buildingSlot);
                    ref readonly BuildingData building = ref entities.Buildings.Read(buildingSlot);
                    return id + ": building, owner " + building.Owner + ", at " + Where(building.Transform);
                case EntityKind.Scenery:
                    entities.Scenery.TryRead(id, out int scenerySlot);
                    ref readonly SceneryData scenery = ref entities.Scenery.Read(scenerySlot);
                    return id + ": scenery, at " + Where(scenery.Transform);
                default:
                    return id + ": " + id.Kind;
            }
        }

        private WorldCoord CellCentre(int cellX, int cellZ)
        {
            MapMetrics metrics = _world.Map.Metrics;
            CellCoord cell = metrics.WrapCell(cellX, cellZ);
            return WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));
        }

        private static string Where(in EntityTransform transform) =>
            transform.Position.UnitsX.ToString(CultureInfo.InvariantCulture) + ", " + transform.Position.UnitsZ.ToString(CultureInfo.InvariantCulture)
            + " (height " + transform.Altitude.ToString(CultureInfo.InvariantCulture) + ", heading "
            + transform.Heading.Steps.ToString(CultureInfo.InvariantCulture) + ")";
    }
}
