using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// <c>vehicles.crew</c> (plan F12.1.2), after <c>vehicles.motion</c>, vehicle pool in slot order, for each vehicle with
    /// riders: drops riders that died or are gone, seats the others on the vehicle's seat offsets turned by its heading (in the
    /// original: side along heading + 512, forward along the heading, up over the vehicle) facing its heading, keeps the
    /// disembark point's validity (found standable and kept while the vehicle is at <c>validDisembarkMaxSpeed</c> or slower)
    /// and carries out a pending leave-all (everyone off once the point is valid). Counts down the boarding wait.
    /// </summary>
    public sealed class CrewSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "vehicles.crew";

        private readonly World _world;

        /// <summary>Riders' seats for <paramref name="world"/>.</summary>
        public CrewSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            EntityRegistry entities = _world.Entities;
            EntityPool<VehicleData> vehicles = entities.Vehicles;
            VehicleCrew crew = _world.Crew;
            int slowEnough = entities.Definitions.Converter.SpeedToSubUnitsPerTick(entities.Definitions.Source.VehicleRules.ValidDisembarkMaxSpeed);
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                ref VehicleData vehicle = ref vehicles.AtSlot(slot);
                if (vehicle.BoardTicks > 0)
                {
                    vehicle.BoardTicks--;
                }

                if (vehicle.Riders == 0 && vehicle.Flags == VehicleFlags.None)
                {
                    continue;
                }

                if (crew.Prune(slot, context.Tick, context.Events) == 0)
                {
                    vehicle.Flags &= ~(VehicleFlags.ValidDisembark | VehicleFlags.LeaveAll);
                    continue;
                }

                Seat(slot, ref vehicle, context.Tick);
                if (vehicle.Movement.Speed > slowEnough)
                {
                    vehicle.Flags &= ~VehicleFlags.ValidDisembark;
                }
                else if ((vehicle.Flags & VehicleFlags.ValidDisembark) == 0 && DisembarkPoint.Find(_world, in vehicle, out _))
                {
                    vehicle.Flags |= VehicleFlags.ValidDisembark;
                }

                if ((vehicle.Flags & (VehicleFlags.LeaveAll | VehicleFlags.ValidDisembark)) == (VehicleFlags.LeaveAll | VehicleFlags.ValidDisembark))
                {
                    vehicle.Flags &= ~VehicleFlags.LeaveAll;
                    crew.LeaveAll(_world, vehicles.IdAt(slot), false, context.Tick, context.Events);
                }
            }
        }

        /// <summary>Where seat <paramref name="seat"/> of <paramref name="vehicle"/> is, and its height.</summary>
        public static WorldCoord SeatPosition(World world, in VehicleData vehicle, int seat, out int altitude) =>
            SeatPosition(world, in vehicle, seat, vehicle.Transform.Position, vehicle.Transform.Altitude, vehicle.Transform.Heading, out altitude);

        // Seat <paramref name="seat"/> of a vehicle standing at (position, altitude, heading).
        private static WorldCoord SeatPosition(World world, in VehicleData vehicle, int seat, WorldCoord at, int vehicleAltitude, Angle vehicleHeading,
            out int altitude)
        {
            ref readonly VehicleStats stats = ref world.Definitions.Vehicle(vehicle.Definition);
            altitude = vehicleAltitude;
            if (seat < 0 || seat >= stats.Seats.Count)
            {
                return at;
            }

            VehicleSeat offset = stats.Seats[seat];
            int heading = vehicleHeading.Steps;
            altitude += offset.Up;
            return world.Map.Metrics.Wrap(at + DisembarkPoint.Ahead(heading, offset.Forward) + DisembarkPoint.Ahead(heading + Angle.QuarterTurn, offset.Side));
        }

        private void Seat(int slot, ref VehicleData vehicle, long tick)
        {
            EntityRegistry entities = _world.Entities;
            VehicleCrew crew = _world.Crew;
            for (int seat = 0; seat < crew.MaxSeats; seat++)
            {
                EntityId id = crew.At(slot, seat);
                if (id.IsNone)
                {
                    continue;
                }

                WorldCoord at = SeatPosition(_world, in vehicle, seat, out int altitude);
                ref readonly EntityTransform transform = ref entities.Units.ReadAtSlot(id.Index).Transform;
                ref readonly EntityTransform carrier = ref vehicle.Transform;
                Angle heading = carrier.Heading;
                ref UnitData rider = ref entities.Units.AtSlot(id.Index);
                if (rider.HopTicks > 0)
                {
                    Hop(id, ref rider, at, altitude, heading, tick);
                    continue;
                }

                // A vehicle that stands (or only bobs) does not turn its riders, so a rider may face its own way there (a
                // dancer facing its shaman).
                bool still = carrier.MovedTick < tick - 1 || (carrier.Position == carrier.PreviousPosition && carrier.Heading == carrier.PreviousHeading);
                if (still)
                {
                    heading = transform.Heading;
                }

                if (transform.Position == at && transform.Altitude == altitude && transform.Heading == heading
                    && (transform.MovedTick == carrier.MovedTick || still))
                {
                    continue;
                }

                entities.MoveUnit(id, at, altitude, heading, tick);

                // The rider moves with its vehicle's step (the same tick, span and previous place), so the view slides both
                // together over the vehicle's turn instead of jumping the rider once a turn.
                ref EntityTransform seated = ref entities.Units.AtSlot(id.Index).Transform;
                seated.PreviousPosition = SeatPosition(_world, in vehicle, seat, carrier.PreviousPosition, carrier.PreviousAltitude, carrier.PreviousHeading,
                    out int previousAltitude);
                seated.PreviousAltitude = previousAltitude;
                seated.PreviousHeading = still ? heading : carrier.PreviousHeading;
                seated.MovedTick = carrier.MovedTick;
                seated.MoveSpan = carrier.MoveSpan;
            }
        }

        // A boarder's hop to its seat: each tick a share of what is left of the way and of the turn to the vehicle's heading,
        // over a lift peaking at getOnLift halfway (the original's +20, +100, +100, +40 by frames left).
        private void Hop(EntityId id, ref UnitData rider, WorldCoord seat, int seatAltitude, Angle heading, long tick)
        {
            VehicleRules rules = _world.Definitions.Source.VehicleRules;
            int total = Math.Max(1, rules.GetOnFrames * _world.ActivityTicksPerTurn);
            int left = Math.Min(rider.HopTicks, total);
            int done = total - left;
            EntityTransform transform = rider.Transform;
            WorldOffset way = _world.Map.Metrics.Offset(transform.Position, seat);
            WorldCoord next = _world.Map.Metrics.Wrap(transform.Position + WorldOffset.FromRaw(way.RawX / left, way.RawZ / left));
            int line = transform.Altitude - Lift(done, total, rules.GetOnLift);
            line += (seatAltitude - line) / left;
            int turn = transform.Heading.DeltaTo(heading);
            Angle facing = transform.Heading + (turn / left);
            rider.HopTicks--;
            if (rider.HopTicks == 0)
            {
                next = seat;
                line = seatAltitude;
                facing = heading;
            }

            _world.Entities.MoveUnit(id, next, line + Lift(done + 1, total, rules.GetOnLift), facing, tick);
        }

        // The lift of a hop <paramref name="done"/> ticks of <paramref name="total"/> in: a parabola peaking at <paramref name="top"/>.
        private static int Lift(int done, int total, int top) => (int)(4L * top * done * (total - done) / ((long)total * total));
    }
}
