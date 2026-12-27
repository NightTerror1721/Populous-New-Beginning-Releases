using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// Who rides which vehicle (plan F12.1.2, D2, D3, D4): the single writer of seats. A flat table of
    /// <see cref="MaxSeats"/> ids per vehicle slot (seat 0 = the driver), mirrored by each rider's <see cref="UnitData.Inside"/> and
    /// <see cref="UnitData.Seat"/> and by <see cref="VehicleData.Riders"/>; the table is derived state (the unit and vehicle fields
    /// are hashed). Boarding and leaving go through <see cref="Board"/> and <see cref="Leave"/> for every caller (orders, the leave
    /// button, huts, deaths). No allocation once the table has grown with the vehicle pool.
    /// </summary>
    public sealed class VehicleCrew : IVehicleCrewView
    {
        private readonly EntityRegistry _entities;
        private EntityId[] _seats = Array.Empty<EntityId>();
        private World _world;

        internal VehicleCrew(EntityRegistry entities, int maxSeats)
        {
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
            MaxSeats = Math.Max(1, maxSeats);
        }

        // The world the queries of the view read (set once by the world that owns the crew).
        internal void Attach(World world) => _world = world;

        /// <summary>True when the vehicle in <paramref name="vehicleSlot"/> is alive and can be used now (<see cref="IsUsable(World, in VehicleData)"/>).</summary>
        public bool IsUsable(int vehicleSlot) =>
            _world != null && _entities.Vehicles.IsAliveSlot(vehicleSlot) && IsUsable(_world, in _entities.Vehicles.ReadAtSlot(vehicleSlot));

        /// <summary>
        /// Where the vessel in <paramref name="vehicleSlot"/> could rest for people to get on, searched from
        /// <paramref name="near"/> (<see cref="ShoreRest.Find"/>); false for a flying vehicle or when there is none.
        /// </summary>
        public bool TryFindRestSpot(int vehicleSlot, WorldCoord near, out WorldCoord spot)
        {
            spot = near;
            return _world != null && _entities.Vehicles.IsAliveSlot(vehicleSlot)
                && ShoreRest.Find(_world, _entities.Vehicles.IdAt(vehicleSlot), near, out spot);
        }

        /// <summary>Seats per vehicle row (<c>vehicleRules.maxSeats</c>).</summary>
        public int MaxSeats { get; }

        /// <summary>Who sits in <paramref name="seat"/> of the vehicle in slot <paramref name="vehicleSlot"/> (none when empty).</summary>
        public EntityId At(int vehicleSlot, int seat)
        {
            int i = (vehicleSlot * MaxSeats) + seat;
            return seat < 0 || seat >= MaxSeats || i >= _seats.Length ? EntityId.None : _seats[i];
        }

        /// <summary>The driver (seat 0) of the vehicle in slot <paramref name="vehicleSlot"/>, or none.</summary>
        public EntityId Driver(int vehicleSlot) => At(vehicleSlot, 0);

        /// <summary>
        /// True when the vehicle can be used now: in service, slower than its cruise speed, and over a coast cell (a vessel) or
        /// a land or coast cell (a flying vehicle), not on a building or a no-access cell.
        /// </summary>
        public static bool IsUsable(World world, in VehicleData vehicle)
        {
            if ((vehicle.Flags & VehicleFlags.OutOfService) != 0 || vehicle.Motion.Motion == VehicleMotion.Stranded)
            {
                return false; // a boat stranded on its side is out of reach until a push throws it back to the sea
            }

            ref readonly VehicleStats stats = ref world.Definitions.Vehicle(vehicle.Definition);
            if (vehicle.Movement.Speed >= stats.Movement.BaseSpeed && vehicle.Movement.IsMoving)
            {
                return false;
            }

            CellCoord cell = world.Map.Metrics.CellOf(vehicle.Transform.Position);
            Terrain.CellTerrain terrain = world.Map.Cells[cell];
            if ((terrain.Flags & Terrain.CellTerrainFlags.NoAccess) != 0)
            {
                return false;
            }

            Terrain.TerrainClass type = Terrain.ShoreShapes.ClassOf(terrain.Shore);
            return stats.Flies ? type != Terrain.TerrainClass.Sea && !world.Footprints.TryGetBuilding(cell, out _) : type == Terrain.TerrainClass.Coast;
        }

        /// <summary>
        /// True when <paramref name="unit"/> may get on <paramref name="vehicle"/> now: a live vehicle in use, a seat free, and
        /// empty or driven by the unit's tribe.
        /// </summary>
        public bool CanBoard(World world, EntityId vehicle, in UnitData unit)
        {
            if (vehicle.Kind != EntityKind.Vehicle || !_entities.Vehicles.IsAlive(vehicle) || _entities.Vehicles.IsDestroyRequested(vehicle))
            {
                return false;
            }

            ref readonly VehicleData data = ref _entities.Vehicles.ReadAtSlot(vehicle.Index);
            if (data.Riders >= Math.Min(MaxSeats, world.Definitions.Vehicle(data.Definition).Capacity) || !IsUsable(world, in data))
            {
                return false;
            }

            if (data.Riders == 0)
            {
                return true;
            }

            EntityId driver = Driver(vehicle.Index);
            return _entities.Units.IsAlive(driver) && _entities.Units.Get(driver).Owner == unit.Owner;
        }

        /// <summary>
        /// Puts <paramref name="unit"/> (on the map, not riding) on <paramref name="vehicle"/>: it stops, takes the first free
        /// seat, the vehicle waits <c>boardTurns</c> and becomes the tribe the unit shows (a disguised spy: his disguise).
        /// Emits <c>vehicle.boarded</c> (and <c>vehicle.owner-changed</c>). False, nothing changed, when it may not board.
        /// </summary>
        public bool Board(World world, EntityId vehicle, EntityId unit, long tick, ISimEventWriter events) =>
            Board(world, vehicle, unit, tick, events, false);

        /// <summary>
        /// <see cref="Board(World, EntityId, EntityId, long, ISimEventWriter)"/>; <paramref name="anywhere"/>: where it stands
        /// is not checked (a vehicle hut's new vehicle takes its driver where it is made).
        /// </summary>
        public bool Board(World world, EntityId vehicle, EntityId unit, long tick, ISimEventWriter events, bool anywhere)
        {
            if (unit.Kind != EntityKind.Unit || !_entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData rider = ref _entities.Units.Get(unit);
            if (!rider.Inside.IsNone || rider.Movement.IsOffFeet || (anywhere ? !_entities.Vehicles.IsAlive(vehicle) : !CanBoard(world, vehicle, in rider)))
            {
                return false;
            }

            Grow(vehicle.Index);
            ref VehicleData data = ref _entities.Vehicles.Get(vehicle);
            int capacity = Math.Min(MaxSeats, world.Definitions.Vehicle(data.Definition).Capacity);
            int row = vehicle.Index * MaxSeats;
            int seat = 0;
            while (seat < capacity && !_seats[row + seat].IsNone)
            {
                seat++;
            }

            if (seat >= capacity)
            {
                return false;
            }

            MovementOrders.Stop(world, unit, tick);
            _seats[row + seat] = unit;
            _entities.PutUnitInVehicle(unit, vehicle);
            rider.Seat = (byte)seat;
            rider.HopTicks = (ushort)Math.Min(ushort.MaxValue, world.Definitions.Source.VehicleRules.GetOnFrames * world.ActivityTicksPerTurn);
            UnitPoses.Restart(ref rider, tick);
            data.Riders++;
            data.BoardTicks = (ushort)Math.Min(ushort.MaxValue, world.Definitions.Source.VehicleRules.BoardTurns * world.ActivityTicksPerTurn);
            events?.Emit(VehicleEvents.BoardedEvent(tick, vehicle, unit, seat));
            TribeId shown = Combat.Disguise.ShownTribe(in rider);
            if (data.Owner != shown)
            {
                TribeId was = data.Owner;
                data.Owner = shown;
                events?.Emit(VehicleEvents.OwnerChangedEvent(tick, vehicle, shown, was));
            }

            return true;
        }

        /// <summary>
        /// Takes rider <paramref name="unit"/> off its vehicle: its seat frees (a new driver moves to seat 0) and it jumps
        /// <c>jumpSpeed</c> toward <paramref name="toward"/> and <c>jumpUp</c> upward from its seat, then carries on with its
        /// current order (its riding activity ends). Emits <c>vehicle.left</c>. False when it is not riding.
        /// </summary>
        public bool Leave(World world, EntityId unit, WorldCoord toward, bool forced, long tick, ISimEventWriter events)
        {
            if (!TakeOff(unit, out EntityId vehicle))
            {
                return false;
            }

            ref UnitData rider = ref _entities.Units.Get(unit);
            WorldOffset away = world.Map.Metrics.Offset(rider.Transform.Position, toward);
            Angle heading = away.RawX == 0 && away.RawZ == 0 ? rider.Transform.Heading : Angle.Atan2(away);
            if (rider.Activity.Kind == ActivityKinds.Riding || rider.Activity.Kind == ActivityKinds.Board)
            {
                ActivityContext c = ActivityContext.For(world, unit, tick, events);
                ActivityMachine.End(in c, ref rider, ActivityExit.Replaced);
            }

            rider.WadingAshore = true;
            VehicleRules rules = world.Definitions.Source.VehicleRules;
            MoverPush.Jump(world, unit, heading, rules.JumpSpeed, rules.JumpUp);
            events?.Emit(VehicleEvents.LeftEvent(tick, vehicle, unit, forced, !forced));
            return true;
        }

        /// <summary>
        /// Throws rider <paramref name="unit"/> out of its vehicle toward the vehicle's disembark point, or straight ahead of
        /// it when there is none. False when it is not riding.
        /// </summary>
        public bool ThrowOut(World world, EntityId unit, long tick, ISimEventWriter events)
        {
            if (unit.Kind != EntityKind.Unit || !_entities.Units.IsAlive(unit))
            {
                return false;
            }

            EntityId vehicle = _entities.Units.Get(unit).Inside;
            if (vehicle.Kind != EntityKind.Vehicle || !_entities.Vehicles.IsAlive(vehicle))
            {
                return false;
            }

            return Leave(world, unit, DisembarkTarget(world, vehicle), true, tick, events);
        }

        /// <summary>
        /// Takes rider <paramref name="unit"/> off its vehicle where it is, with no jump (a rider that died aboard, a removal). False
        /// when it is not riding.
        /// </summary>
        public bool Drop(EntityId unit, long tick, ISimEventWriter events)
        {
            if (!TakeOff(unit, out EntityId vehicle))
            {
                return false;
            }

            events?.Emit(VehicleEvents.LeftEvent(tick, vehicle, unit, true, false));
            return true;
        }

        /// <summary>
        /// Every rider of <paramref name="vehicle"/> leaves toward its disembark point (or straight ahead of it when there is none),
        /// last seat first; <paramref name="forced"/>: thrown out (the vehicle's death). Returns how many left.
        /// </summary>
        public int LeaveAll(World world, EntityId vehicle, bool forced, long tick, ISimEventWriter events)
        {
            if (vehicle.Kind != EntityKind.Vehicle || !_entities.Vehicles.IsAlive(vehicle))
            {
                return 0;
            }

            ref readonly VehicleData data = ref _entities.Vehicles.ReadAtSlot(vehicle.Index);
            if (data.Riders == 0)
            {
                return 0;
            }

            WorldCoord point = DisembarkTarget(world, vehicle);
            int left = 0;
            int row = vehicle.Index * MaxSeats;
            for (int seat = MaxSeats - 1; seat >= 0; seat--)
            {
                if (row + seat < _seats.Length && !_seats[row + seat].IsNone && Leave(world, _seats[row + seat], point, forced, tick, events))
                {
                    left++;
                }
            }

            return left;
        }

        // Where riders thrown out of a vehicle head: its disembark point, else straight ahead of it.
        private WorldCoord DisembarkTarget(World world, EntityId vehicle)
        {
            ref readonly VehicleData data = ref _entities.Vehicles.ReadAtSlot(vehicle.Index);
            if (DisembarkPoint.Find(world, in data, out WorldCoord point))
            {
                return point;
            }

            return world.Map.Metrics.Wrap(data.Transform.Position + DisembarkPoint.Ahead(data.Transform.Heading.Steps,
                world.Definitions.Vehicle(data.Definition).Definition.DisembarkAhead));
        }

        /// <summary>
        /// Copies the riders of <paramref name="vehicle"/> (seat order) into <paramref name="into"/>; returns how many (at most its
        /// length).
        /// </summary>
        public int RidersOf(EntityId vehicle, Span<EntityId> into)
        {
            if (vehicle.Kind != EntityKind.Vehicle || !_entities.Vehicles.IsAlive(vehicle))
            {
                return 0;
            }

            int count = 0;
            int row = vehicle.Index * MaxSeats;
            for (int seat = 0; seat < MaxSeats && count < into.Length && row + seat < _seats.Length; seat++)
            {
                EntityId id = _seats[row + seat];
                if (!id.IsNone)
                {
                    into[count++] = id;
                }
            }

            return count;
        }

        /// <summary>
        /// Drops seats whose rider is gone, dead or no longer aboard this vehicle, and fills seat 0 again (the seat system, each
        /// tick, for a vehicle with riders). Returns the riders left.
        /// </summary>
        internal int Prune(int vehicleSlot, long tick, ISimEventWriter events)
        {
            if (vehicleSlot * MaxSeats >= _seats.Length)
            {
                return 0;
            }

            EntityId vehicle = _entities.Vehicles.IdAt(vehicleSlot);
            ref VehicleData data = ref _entities.Vehicles.AtSlot(vehicleSlot);
            int row = vehicleSlot * MaxSeats;
            int riders = 0;
            for (int seat = 0; seat < MaxSeats; seat++)
            {
                EntityId id = _seats[row + seat];
                if (id.IsNone)
                {
                    continue;
                }

                if (!_entities.Units.IsAlive(id) || _entities.Units.Get(id).Inside != vehicle)
                {
                    _seats[row + seat] = EntityId.None;
                    continue;
                }

                if (Units.LifeMachine.IsDying(in _entities.Units.Get(id)))
                {
                    _seats[row + seat] = EntityId.None;
                    _entities.TakeUnitOffVehicle(id);
                    events?.Emit(VehicleEvents.LeftEvent(tick, vehicle, id, true, false));
                    continue;
                }

                riders++;
            }

            data.Riders = (byte)riders;
            Compact(row);
            return riders;
        }

        /// <summary>A vehicle slot is being released: its riders are put off where they sit (the slot may be reused).</summary>
        internal void OnVehicleReleasing(int vehicleSlot, long tick, ISimEventWriter events)
        {
            int row = vehicleSlot * MaxSeats;
            if (row >= _seats.Length)
            {
                return;
            }

            // Each seat is emptied before its rider is taken off: no compaction moves a rider into a seat already passed.
            EntityId vehicle = _entities.Vehicles.IdAt(vehicleSlot);
            for (int seat = 0; seat < MaxSeats; seat++)
            {
                EntityId id = _seats[row + seat];
                _seats[row + seat] = EntityId.None;
                if (!id.IsNone && _entities.Units.IsAlive(id) && _entities.Units.Get(id).Inside == vehicle)
                {
                    _entities.TakeUnitOffVehicle(id);
                    events?.Emit(VehicleEvents.LeftEvent(tick, vehicle, id, true, false));
                }
            }

            _entities.Vehicles.AtSlot(vehicleSlot).Riders = 0;
        }

        // Frees the seat of a rider and fills seat 0 again; false when it is not riding.
        private bool TakeOff(EntityId unit, out EntityId vehicle)
        {
            vehicle = EntityId.None;
            if (unit.Kind != EntityKind.Unit || !_entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData rider = ref _entities.Units.Get(unit);
            if (rider.Inside.Kind != EntityKind.Vehicle)
            {
                return false;
            }

            vehicle = rider.Inside;
            int row = vehicle.Index * MaxSeats;
            if (row + rider.Seat < _seats.Length && _seats[row + rider.Seat] == unit)
            {
                _seats[row + rider.Seat] = EntityId.None;
            }

            rider.HopTicks = 0;
            _entities.TakeUnitOffVehicle(unit);
            if (_entities.Vehicles.IsAlive(vehicle))
            {
                ref VehicleData data = ref _entities.Vehicles.Get(vehicle);
                if (data.Riders > 0)
                {
                    data.Riders--;
                }

                data.Flags &= ~VehicleFlags.ValidDisembark;
                Compact(row);
            }

            return true;
        }

        // The driver left: the first rider in a later seat moves to seat 0.
        private void Compact(int row)
        {
            if (row >= _seats.Length || !_seats[row].IsNone)
            {
                return;
            }

            for (int seat = 1; seat < MaxSeats; seat++)
            {
                EntityId id = _seats[row + seat];
                if (id.IsNone)
                {
                    continue;
                }

                _seats[row] = id;
                _seats[row + seat] = EntityId.None;
                _entities.Units.Get(id).Seat = 0;
                return;
            }
        }

        private void Grow(int vehicleSlot)
        {
            int needed = (Math.Max(vehicleSlot + 1, _entities.Vehicles.Capacity)) * MaxSeats;
            if (_seats.Length < needed)
            {
                Array.Resize(ref _seats, needed);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_seats);
            // not saved, fixed at build: MaxSeats
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _seats, 1 << 24);
        }
    }
}
