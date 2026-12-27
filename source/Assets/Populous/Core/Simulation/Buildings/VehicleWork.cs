using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Movement;
using Populous.Simulation.Terrain;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>vehicles</c>: a vehicle hut's occupants are workers that stay on the map (<see cref="VehicleWorkActivity"/>) and are
    /// listed in its occupants run until an order takes them away. A lone worker goes for wood after <c>hutLoneFetchTurns</c>
    /// of work; with more, workers go for wood while fewer than half fetch (<see cref="FetchWoodActivity"/> with the hut as
    /// consumer, which takes wood while it has workers, up to the vehicle's cost). With the wood in and a worker at hand, the
    /// vehicle is made at the exit point (the definition's <c>exitAhead</c> at <c>exitTurn</c> from the shape's spawn point,
    /// lifted <c>exitLift</c>), the first worker boards it as its driver and it sets off: a boat to the nearest free coast cell
    /// it can reach (<see cref="ShoreRest"/>, where people can get on), else <c>hutLaunchDistance</c> away (a coastal hut along
    /// its heading, the others at a random heading); the workers stay, for every tribe (the original's computer let them all
    /// go). Events 806 <c>vehicle.hut-started</c> (first wood in), 807 <c>vehicle.made</c>.
    /// </summary>
    public sealed class VehicleWork : IBuildingWork
    {
        private readonly int[] _makes;
        private readonly EntityId[] _workers = new EntityId[16];

        /// <summary>The vehicle work of <paramref name="definitions"/>' buildings.</summary>
        public VehicleWork(MatchDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _makes = new int[definitions.BuildingCount];
            for (int i = 0; i < _makes.Length; i++)
            {
                string vehicle = definitions.Building(DefinitionIndex.FromInt(i)).Definition.Makes;
                _makes[i] = vehicle != null && definitions.TryFindVehicle(vehicle, out DefinitionIndex index) ? index.Value : -1;
            }
        }

        /// <inheritdoc />
        public string Name => "vehicles";

        /// <inheritdoc />
        public bool KeepsOccupantsOut => true;

        /// <summary>The vehicle <paramref name="building"/> makes, or false when it makes none.</summary>
        public bool TryMakes(DefinitionIndex building, out DefinitionIndex vehicle)
        {
            int value = building.Value < _makes.Length ? _makes[building.Value] : -1;
            vehicle = value >= 0 ? DefinitionIndex.FromInt(value) : default;
            return value >= 0;
        }

        /// <summary>
        /// The work and exit point of <paramref name="building"/> (anchor + (spawn − 4 · anchor) · 64 for its quarter, then
        /// exitAhead at heading + exitTurn).
        /// </summary>
        public static WorldCoord ExitPoint(World world, in BuildingData building) => ExitPoint(world.Definitions, world.Map.Metrics, in building);

        /// <summary>The work and exit point of <paramref name="building"/> (for the views: the construction thing's place).</summary>
        public static WorldCoord ExitPoint(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building)
        {
            BuildingDefinition definition = definitions.Building(building.Definition).Definition;
            WorldCoord anchor = BuildingPoints.Spawn(definitions, metrics, in building);
            return metrics.Wrap(anchor + DisembarkPoint.Ahead(building.Transform.Heading.Steps + definition.ExitTurn, definition.ExitAhead));
        }

        /// <summary>
        /// The stage of a hut's construction thing: clamp((wood × 4 − 1) / (cost − 1), 0, 3) on the original's wood units (100
        /// a log); 0 without wood.
        /// </summary>
        public static int ScaffoldStage(int wood, int cost)
        {
            if (wood <= 0)
            {
                return 0;
            }

            int stage = ((wood * 100 * 4) - 1) / Math.Max(1, (cost * 100) - 1);
            return Math.Max(0, Math.Min(3, stage));
        }

        /// <summary>True when <paramref name="unit"/> is one of <paramref name="hut"/>'s workers fetching wood for it.</summary>
        public static bool IsFetching(in UnitData unit, EntityId hut) =>
            unit.Activity.Kind == ActivityKinds.FetchWood && unit.Activity.Other == hut;

        /// <inheritdoc />
        public bool Turn(World world, EntityId id, ref BuildingData building, long own, SimContext context)
        {
            int count = Workers(world, id, in building);
            building.VehicleWorkers = (byte)Math.Min(255, count);
            if (count == 0 || !TryMakes(building.Definition, out DefinitionIndex vehicle))
            {
                return false;
            }

            if (building.VehicleWood > 0 && !building.VehicleStarted)
            {
                building.VehicleStarted = true;
                context.Events?.Emit(VehicleEvents.HutStartedEvent(context.Tick, id, building.Owner));
            }

            EntityPool<UnitData> units = world.Entities.Units;
            VehicleRules rules = world.Definitions.Source.VehicleRules;
            int fetching = 0;
            int first = -1;
            for (int i = 0; i < count; i++)
            {
                ref UnitData unit = ref units.Get(_workers[i]);
                if (IsFetching(in unit, id))
                {
                    fetching++;
                    continue;
                }

                if (unit.Activity.Kind != ActivityKinds.VehicleWork || unit.Activity.Other != id)
                {
                    ActivityContext c = ActivityContext.For(world, _workers[i], context.Tick, context.Events);
                    if (!ActivityMachine.Change(in c, ref unit, ActivityKinds.VehicleWork, default, ActivityExit.Replaced))
                    {
                        continue; // held by a flying hunter: not its worker any more
                    }

                    unit = ref units.Get(_workers[i]);
                    unit.Activity.Other = id;
                }

                first = first < 0 ? i : first;
            }

            // Who goes for wood: a lone worker after its turns of work; else one while fewer than half fetch.
            int cost = world.Definitions.Vehicle(vehicle).Definition.WoodCost;
            if (first >= 0 && building.VehicleWood < cost)
            {
                ref UnitData worker = ref units.Get(_workers[first]);
                bool send = count < 2 ? worker.Activity.SubTimer >= rules.HutLoneFetchTurns : fetching < (count + 1) / 2;
                if (send)
                {
                    SendForWood(world, _workers[first], id, context);
                    first = NextWorker(world, id, count, first);
                }
            }

            if (first >= 0 && building.VehicleWood >= cost)
            {
                Make(world, id, ref building, vehicle, _workers[first], context);
            }

            return false;
        }

        // Lists the hut's live workers into _workers: a dead one, one taken by an order, one gone into a building or a vehicle,
        // or another tribe's, is dropped from its occupants.
        private int Workers(World world, EntityId id, in BuildingData building)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            int count = 0;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(id.Index, RosterKind.Occupants);
                EntityId gone = EntityId.None;
                count = 0;
                for (int i = 0; i < occupants.Length && gone.IsNone; i++)
                {
                    EntityId unit = occupants[i];
                    if (!units.IsAlive(unit) || units.IsDestroyRequested(unit))
                    {
                        gone = unit;
                        continue;
                    }

                    ref readonly UnitData data = ref units.ReadAtSlot(unit.Index);
                    if (!data.Inside.IsNone || TakenByOrder(in data, id) || data.Owner != building.Owner
                        || data.Life != Units.UnitLife.Alive)
                    {
                        gone = unit;
                    }
                    else if (count < _workers.Length)
                    {
                        _workers[count++] = unit;
                    }
                }

                if (gone.IsNone)
                {
                    return count;
                }

                world.Rosters.Remove(id.Index, RosterKind.Occupants, gone);
            }

            return count;
        }

        // An order other than the one that brought it in (still finishing on the turn it entered) takes a worker away.
        private static bool TakenByOrder(in UnitData unit, EntityId hut) =>
            !unit.Activity.Order.IsNone && !(unit.Activity.Kind == ActivityKinds.EnterBuilding && unit.Activity.Other == hut);

        private int NextWorker(World world, EntityId hut, int count, int after)
        {
            for (int i = after + 1; i < count; i++)
            {
                if (!IsFetching(in world.Entities.Units.ReadAtSlot(_workers[i].Index), hut))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void SendForWood(World world, EntityId unit, EntityId hut, SimContext context)
        {
            ref UnitData data = ref world.Entities.Units.Get(unit);
            ActivityContext c = ActivityContext.For(world, unit, context.Tick, context.Events);
            if (!ActivityMachine.Change(in c, ref data, ActivityKinds.FetchWood, default, ActivityExit.Replaced))
            {
                return;
            }

            data = ref world.Entities.Units.Get(unit);
            FetchWoodActivity.Start(in c, ref data, hut);
        }

        // The vehicle comes out: wood spent, made at the exit, the first worker its driver, sent off.
        private static void Make(World world, EntityId hut, ref BuildingData building, DefinitionIndex vehicle, EntityId driver, SimContext context)
        {
            ref readonly UnitData chosen = ref world.Entities.Units.ReadAtSlot(driver.Index);
            if (!chosen.Inside.IsNone || chosen.Movement.IsOffFeet)
            {
                return; // its driver cannot get on now (knocked down): next turn
            }

            BuildingDefinition definition = world.Definitions.Building(building.Definition).Definition;
            bool coastal = world.Definitions.Building(building.Definition).Has(BuildingRoles.Coastal);

            // a boathouse makes its boat on the centre of its shape's launch cell (mask 0x10, the middle of its sea side) on
            // the ground there; the others at the exit point, lifted by the type's exit height.
            WorldCoord at = default;
            bool launched = coastal && BuildingPoints.TryLaunch(world.Definitions, world.Map.Metrics, in building, out at);
            if (!launched)
            {
                at = ExitPoint(world, in building);
            }

            int altitude = new TerrainSampler(world.Map).HeightAt(at) + (launched ? 0 : definition.ExitLift);
            TribeId owner = building.Owner;
            Angle heading = building.Transform.Heading;
            if (!world.Entities.TryCreateVehicle(vehicle, owner, at, heading, altitude, out EntityId made))
            {
                return; // the pool is full: tries again on its next turn
            }

            building = ref world.Entities.Buildings.Get(hut);
            building.VehicleWood = 0;
            building.VehicleStarted = false;
            world.Rosters.Remove(hut.Index, RosterKind.Occupants, driver);
            ref UnitData unit = ref world.Entities.Units.Get(driver);
            ActivityContext c = ActivityContext.For(world, driver, context.Tick, context.Events);
            ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);
            world.Crew.Board(world, made, driver, context.Tick, context.Events, true);

            // A boat drives to the nearest free coast cell it can reach and rests there, where people can get on; with none, or
            // made elsewhere, it heads out along the hut's heading; a balloon at a random one.
            WorldCoord goal;
            if (!launched || !ShoreRest.Find(world, made, at, out goal))
            {
                int launch = coastal ? heading.Steps : world.Rng.NextInt(Angle.StepsPerTurn);
                goal = world.Map.Metrics.Wrap(at + DisembarkPoint.Ahead(launch, world.Definitions.Source.VehicleRules.HutLaunchDistance));
            }

            if (!goal.Equals(at))
            {
                MovementOrders.Begin(world, made, goal, context.Tick);
            }

            context.Events?.Emit(VehicleEvents.MadeEvent(context.Tick, made, hut, owner));
        }
    }
}
