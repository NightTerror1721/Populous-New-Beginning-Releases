using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Resources;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Units going into and out of buildings: an occupant is listed in the building's occupants run, out of the spatial index
    /// and of movement, unselected and hidden; it comes back out where it went in (inside the model) and walks out through the
    /// door to the cell one cell in front of it (plan F9.17).
    /// </summary>
    public static class HutOccupancy
    {
        /// <summary>
        /// True when <paramref name="building"/> is a live, finished (active) building of <paramref name="tribe"/> with a room.
        /// With <c>economy.damage.damagedStopsWorking</c> (the game's 1) a damaged one is under construction and holds nobody;
        /// with 0 it stays active and still holds people.
        /// </summary>
        public static bool CanHold(World world, EntityId building, TribeId tribe)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            if (building.Kind != EntityKind.Building || !buildings.IsAlive(building) || buildings.IsDestroyRequested(building))
            {
                return false;
            }

            ref readonly BuildingData data = ref buildings.ReadAtSlot(building.Index);
            return data.Owner == tribe && data.Phase == BuildingPhase.Active && world.Definitions.Building(data.Definition).Room > 0
                && world.BuildingWorks.Of(data.Definition) != null; // no work (vehicles, the prison): holds nobody yet
        }


        /// <summary>True when occupants of <paramref name="building"/> stay drawn (garrison: the drum tower, plan F9.18).</summary>
        public static bool IsShown(IWorldView world, EntityId building) =>
            world.Entities.Buildings.TryRead(building, out int slot)
            && world.Definitions.Building(world.Entities.Buildings.Read(slot).Definition).Has(Populous.Data.Definitions.BuildingRoles.Garrison);

        /// <summary>
        /// True when the occupants of a building of <paramref name="definition"/> stay on the map, in its cell lists: the drum
        /// tower's guard (mode 0, moved to attach point 1) and the trainees of a training building (mode 3, where they
        /// stopped). A hut's dwellers (mode 0) are taken off them; a vehicle hut's workers never go inside here. Hazards that
        /// walk a cell's list reach these; ours keep them out of the units index, so a selector asks for them
        /// (<c>occupants</c>).
        /// </summary>
        public static bool StaysOnTheMap(MatchDefinitions definitions, DefinitionIndex definition)
        {
            ref readonly BuildingStats stats = ref definitions.Building(definition);
            return stats.Has(Populous.Data.Definitions.BuildingRoles.Garrison) || stats.Has(Populous.Data.Definitions.BuildingRoles.Training);
        }

        /// <summary>Places left: room − occupants − units walking in (0 when the building is gone).</summary>
        public static int FreeRoom(IWorldView world, EntityId building)
        {
            if (!world.Entities.Buildings.TryRead(building, out int slot))
            {
                return 0;
            }

            ref readonly BuildingData data = ref world.Entities.Buildings.Read(slot);
            int room = world.Definitions.Building(data.Definition).Room;
            return room - world.Rosters.Count(slot, RosterKind.Occupants) - data.OccupantsIncoming;
        }

        /// <summary>
        /// Puts <paramref name="unit"/> inside <paramref name="building"/>: stops it (a selected person stays selected), adds
        /// it to the occupants, takes it out of the map and emits <c>building.entered</c>. Wood it carries goes to the hut's
        /// upgrade stock when it has a next level. False (nothing changes) when the building has no place left.
        /// </summary>
        public static bool Enter(World world, EntityId unit, ref UnitData data, EntityId building, long tick, ISimEventWriter events)
        {
            ref readonly BuildingData target = ref world.Entities.Buildings.ReadAtSlot(building.Index);
            int room = world.Definitions.Building(target.Definition).Room;
            if (world.Rosters.Count(building.Index, RosterKind.Occupants) >= room
                || world.Rosters.Add(building.Index, RosterKind.Occupants, unit) < 0)
            {
                return false;
            }

            MovementOrders.Stop(world, unit, tick);
            if (world.BuildingWorks.Of(target.Definition)?.KeepsOccupantsOut == true)
            {
                // A vehicle hut's worker (plan F12.1.5): listed, never put inside; the hut's work sets it working.
                events?.Emit(HutEvents.Occupant(tick, SimEventKinds.BuildingEntered, building, unit));
                return true;
            }

            // A selected person stays selected inside (Krampus's 1.5 review): the building's popup shows it and any order takes
            // it out first (OrderIssue).
            if (data.CarriedWood > 0)
            {
                Wood.Drop(world, unit, ref data, data.Transform.Position, tick, events); // never inside with wood
            }
            // A preacher entering a drum tower preaches from it.
            bool preacher = world.Definitions.Building(target.Definition).Has(Data.Definitions.BuildingRoles.Garrison)
                && world.Definitions.Unit(data.Definition).Combat.Has(Data.Definitions.CombatFlags.Preaches);
            if (IsShown(world, building))
            {
                // The drum tower's guard stands on the tower's attach point 1, sitting; everyone else is hidden where it went
                // in.
                ref readonly BuildingData tower = ref world.Entities.Buildings.ReadAtSlot(building.Index);
                if (BuildingPoints.TryAttach(world.Definitions, world.Map.Metrics, in tower,
                    world.Definitions.Building(tower.Definition).Definition.GuardPoint, out WorldCoord at, out int height))
                {
                    int altitude = new TerrainSampler(world.Map).HeightAt(at) + height;
                    if (preacher)
                    {
                        // CMD 31: it stands on the tower's spawn point at that height.
                        at = BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in tower);
                    }

                    world.Entities.MoveUnit(unit, at, altitude, data.Transform.Heading, tick);
                }

                UnitPoses.Set(ref data, UnitPose.Sitting, tick);
            }

            world.Entities.PutUnitInside(unit, building);
            if (preacher)
            {
                Combat.Preaching.PreachInTower(world, unit, ref data, tick);
            }

            events?.Emit(HutEvents.Occupant(tick, SimEventKinds.BuildingEntered, building, unit));
            return true;
        }

        /// <summary>
        /// Takes <paramref name="unit"/> out of its building at the door's drop point and emits <c>building.left</c>.
        /// Nothing happens to a unit that is not inside.
        /// </summary>
        public static void Leave(World world, EntityId unit, long tick, ISimEventWriter events)
        {
            ref UnitData data = ref world.Entities.Units.Get(unit);
            EntityId building = data.Inside;
            if (!data.InBuilding)
            {
                return; // a rider leaves through the vehicle crew (F12)
            }

            world.Rosters.Remove(building.Index, RosterKind.Occupants, unit);
            // Back on the map where it vanished (inside the model), then out through the door to the point one cell in front of
            // it (plan F9.17).
            WorldCoord at = data.Transform.Position;
            if (data.Pose == UnitPose.Sitting)
            {
                UnitPoses.Set(ref data, UnitPose.Standing, tick);
            }

            world.Entities.TakeUnitOut(unit, at, new TerrainSampler(world.Map).HeightAt(at), tick);
            if (world.Entities.Buildings.IsAlive(building))
            {
                world.Entities.Buildings.Get(building).DoorBusyTurns =
                    (byte)Math.Min(byte.MaxValue, world.Definitions.Source.Economy.Huts.DoorBusyLeaveTurns);
                WalkOut(world, unit, building, tick);
            }

            events?.Emit(HutEvents.Occupant(tick, SimEventKinds.BuildingLeft, building, unit));
        }

        /// <summary>
        /// Walks <paramref name="unit"/>, standing inside <paramref name="building"/>, out as the original does for one leaving
        /// or just born: straight to the door, then to the centre of the cell just in front of it (the door's cell, off the
        /// body; Krampus, 1.5).
        /// </summary>
        public static void WalkOut(World world, EntityId unit, EntityId building, long tick) =>
            MovementOrders.Begin(world, unit, FrontCell(world, building), tick, exact: true);

        /// <summary>The centre of the cell just in front of the door (where people come out to and the crew steps off to).</summary>
        public static WorldCoord FrontCell(World world, EntityId building)
        {
            BuildingPoints.DoorPoints(world.Entities, building, out WorldCoord door, out _);
            return world.Map.Metrics.CellCenter(world.Map.Metrics.CellOf(door));
        }

        /// <summary>Drops occupant ids that are dead or no longer inside this building (building slot <paramref name="slot"/>).</summary>
        public static void Prune(World world, int slot, EntityId building)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            for (int i = occupants.Length - 1; i >= 0; i--)
            {
                EntityId unit = occupants[i];
                if (!units.IsAlive(unit) || units.ReadAtSlot(unit.Index).Inside != building)
                {
                    world.Rosters.Remove(slot, RosterKind.Occupants, unit);
                    occupants = world.Rosters.Of(slot, RosterKind.Occupants);
                }
            }
        }

        /// <summary>
        /// An attacker rummages in <paramref name="building"/> (the original attack sub-step 0x25): its last occupant is put
        /// out at the door. False when nobody was inside.
        /// </summary>
        public static bool EjectOne(World world, EntityId building, long tick, ISimEventWriter events, out EntityId unit)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                if (occupants.Length == 0)
                {
                    break;
                }

                unit = occupants[occupants.Length - 1];
                if (units.IsAlive(unit) && units.ReadAtSlot(unit.Index).Inside == building)
                {
                    Leave(world, unit, tick, events);
                    return true;
                }

                world.Rosters.Remove(building.Index, RosterKind.Occupants, unit); // a stale entry
            }

            unit = EntityId.None;
            return false;
        }

        /// <summary>Puts every occupant of <paramref name="building"/> out at its door.</summary>
        public static void EjectAll(World world, EntityId building, long tick, ISimEventWriter events)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                if (occupants.Length == 0)
                {
                    return;
                }

                EntityId unit = occupants[occupants.Length - 1];
                if (units.IsAlive(unit) && units.ReadAtSlot(unit.Index).Inside == building)
                {
                    Leave(world, unit, tick, events);
                }
                else
                {
                    world.Rosters.Remove(building.Index, RosterKind.Occupants, unit);
                }
            }
        }

    }
}
