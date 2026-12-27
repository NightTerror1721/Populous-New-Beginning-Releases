using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// Where a boat rests so people can get on: a coast cell, not a building's or a no-access one, with no other vehicle in it
    /// and a shore spot a person can stand on (so the boat by its own boathouse, whose shore side is the hut, moves along the
    /// coast). Its own cell when that is one, else the nearest in rings up to <c>shoreSearchCells</c> out that the boat can
    /// reach on its layer, testing at most <c>shoreSearchTries</c> of them. A boat only counts as usable (boardable) on a coast
    /// cell (<see cref="VehicleCrew.IsUsable"/>). No allocation.
    /// </summary>
    public static class ShoreRest
    {
        /// <summary>True when <paramref name="vehicle"/> (a vessel) is on a cell it may rest on.</summary>
        public static bool IsRestingCell(World world, EntityId vehicle, CellCoord cell)
        {
            CellTerrain terrain = world.Map.Cells[cell];
            if (ShoreShapes.ClassOf(terrain.Shore) != TerrainClass.Coast || (terrain.Flags & CellTerrainFlags.NoAccess) != 0
                || world.Footprints.TryGetBuilding(cell, out _) || !DisembarkPoint.HasStandableShoreSpot(world, cell))
            {
                return false;
            }

            EntityRegistry entities = world.Entities;
            int index = world.Map.Metrics.CellIndex(cell);
            for (int slot = entities.VehicleIndex.First(index); slot >= 0; slot = entities.VehicleIndex.Next(slot))
            {
                if (entities.Vehicles.IdAt(slot) != vehicle && !entities.Vehicles.IsDestroyRequested(entities.Vehicles.IdAt(slot)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The spot <paramref name="vehicle"/> (a vessel) should rest at, searched in rings around <paramref name="from"/> (its own
        /// position for a new boat, the gathering point of the people who will board for the AI): false when it is a flying
        /// vehicle or no coast cell its layer reaches from where it floats was found.
        /// </summary>
        public static bool Find(World world, EntityId vehicle, WorldCoord from, out WorldCoord spot)
        {
            spot = from;
            ref readonly VehicleData data = ref world.Entities.Vehicles.ReadAtSlot(vehicle.Index);
            int layerIndex = world.Definitions.Vehicle(data.Definition).Movement.LayerIndex;
            if (world.Definitions.Vehicle(data.Definition).Flies || layerIndex < 0)
            {
                return false;
            }

            VehicleRules rules = world.Definitions.Source.VehicleRules;
            MapMetrics map = world.Map.Metrics;
            CellCoord centre = map.CellOf(from);
            CellCoord boatCell = map.CellOf(data.Transform.Position);
            if (centre.X == boatCell.X && centre.Z == boatCell.Z && IsRestingCell(world, vehicle, centre))
            {
                spot = data.Transform.Position; // already resting where it floats
                return true;
            }

            NavLayer layer = world.Navigation[layerIndex];
            NavMetrics nav = world.Navigation.Metrics;
            int own = layer.Regions.AttachedRegion(nav.NodeOf(data.Transform.Position));
            int tries = 0;
            for (int r = 0; r <= rules.ShoreSearchCells && tries < rules.ShoreSearchTries; r++)
            {
                for (int i = 0, length = r == 0 ? 1 : 8 * r; i < length && tries < rules.ShoreSearchTries; i++)
                {
                    CellCoord cell = IdleSearches.RingCell(map, centre, r, i);
                    if (!IsRestingCell(world, vehicle, cell))
                    {
                        continue;
                    }

                    tries++;
                    WorldCoord at = map.CellCenter(cell);
                    if (own != 0 && layer.Regions.AttachedRegion(nav.NodeOf(at)) == own)
                    {
                        spot = at;
                        return true;
                    }
                }
            }

            return false;
        }
    
        /// <summary>
        /// At level start every vessel is moved onto <see cref="Find"/> of its own position (one resting on a coast cell
        /// stays), facing away from the shore, so people can board it. Returns how many were moved.
        /// </summary>
        public static int SettleLevelBoats(World world)
        {
            EntityRegistry entities = world.Entities;
            MapMetrics map = world.Map.Metrics;
            int moved = 0;
            for (int slot = 0; slot < entities.Vehicles.HighWater; slot++)
            {
                if (!entities.Vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = entities.Vehicles.IdAt(slot);
                ref readonly VehicleData data = ref entities.Vehicles.ReadAtSlot(slot);
                if (world.Definitions.Vehicle(data.Definition).Flies || !Find(world, id, data.Transform.Position, out WorldCoord spot))
                {
                    continue; // a boat resting where it is keeps its place (spot = its position) and is turned too
                }

                Angle away = Arrival.ShoreDirection(world.Map, map.CellOf(spot), data.Transform.Heading) + (Angle.StepsPerTurn / 2);
                entities.MoveVehicle(id, spot, data.Transform.Altitude, away, world.Tick);
                ref VehicleData placed = ref entities.Vehicles.Get(id);
                placed.Transform.PreviousPosition = placed.Transform.Position; // placed, not moved: nothing to draw between
                placed.Transform.PreviousAltitude = placed.Transform.Altitude;
                placed.Transform.PreviousHeading = placed.Transform.Heading;
                moved++;
            }

            return moved;
        }
    }
}
