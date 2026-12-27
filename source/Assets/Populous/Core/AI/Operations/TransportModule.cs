using System;
using Populous.AI.Claims;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Units;
using Populous.Simulation.Vehicles;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Transport manager, first part (plan F15.10a, design module <c>transport</c>): the fleet. Every 16 turns, for boats
    /// and balloons, the fleet target = ⌈people asked for (<see cref="RequestFleet"/>, by the route planner's Boat and
    /// Balloon waves) / <c>peoplePerBoat</c> (<c>peoplePerBalloon</c>)⌉, capped by <c>maxVehicles</c>. Short of it: no hut
    /// of that kind → Construction is asked for one; a finished hut without workers → <see cref="WorkersPerHut"/> idle braves
    /// work it (a BuildVehicle task, cancelled once the fleet is made). With <c>fetchFar</c>, a vehicle with only its driver aboard standing idle
    /// beyond the defence radius + <see cref="FarMarginCells"/> is steered home (a FetchVehicle task). Ferry trips come next
    /// (F15.10b).
    /// </summary>
    public sealed class TransportModule : IAiModule, Ports.IFleetPlanner
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new TransportFactory();

        /// <summary>Braves sent to work a vehicle hut.</summary>
        public const int WorkersPerHut = 2;

        /// <summary>A vehicle this many cells beyond the defence radius counts as far.</summary>
        public const int FarMarginCells = 8;

        /// <summary>A fetched vehicle is home within this many cells of its spot.</summary>
        public const int HomeCells = 4;

        /// <summary>Ticks a hut request to Construction lasts (renewed while needed).</summary>
        public const long RequestTicks = 48 * 60;

        private const int Kinds = 2;

        private readonly TribeAi _ai;
        private readonly int[] _people = new int[Kinds];
        private readonly long[] _until = new long[Kinds];
        private readonly long[] _blockedUntil = new long[Kinds];
        private readonly AiTaskId[] _work = new AiTaskId[Kinds];
        private readonly EntityId[] _picked = new EntityId[WorkersPerHut];
        private int[] _hutOf;
        private long _lastTick;

        private TransportModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Transport;

        /// <inheritdoc />
        public int PeriodTurns => 16;

        /// <summary>
        /// Asks for vehicles to carry <paramref name="people"/> people by <paramref name="mode"/> (Boat or Balloon) until
        /// <paramref name="untilTick"/> (renew it while the need lasts); the largest live ask counts.
        /// </summary>
        public void RequestFleet(AttackMode mode, int people, long untilTick)
        {
            int kind = KindOf(mode);
            if (kind < 0 || people <= 0)
            {
                return;
            }

            // While both asks are live the larger count holds; the later end holds too (a slight overcount, never a shrink).
            if (_until[kind] <= _lastTick)
            {
                _people[kind] = 0;
            }

            _people[kind] = Math.Max(_people[kind], people);
            _until[kind] = Math.Max(_until[kind], untilTick);
        }

        /// <summary>The fleet target of <paramref name="mode"/> (Boat or Balloon) at <paramref name="tick"/>.</summary>
        public int Target(in AiContext context, AttackMode mode)
        {
            int kind = KindOf(mode);
            if (kind < 0 || _until[kind] <= context.Tick || _people[kind] <= 0)
            {
                return 0;
            }

            int per = PeoplePer(context, mode);
            return Math.Min(context.Parameters.Get(_ai.TransportParameters.MaxVehicles), (_people[kind] + per - 1) / per);
        }

        /// <summary>Own vehicles of <paramref name="mode"/> (Boat or Balloon) still in service.</summary>
        public int Fleet(in AiContext context, AttackMode mode)
        {
            int kind = KindOf(mode);
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            int count = 0;
            for (int slot = 0; kind >= 0 && slot < vehicles.HighWater; slot++)
            {
                if (vehicles.IsAliveSlot(slot) && InService(vehicles.Read(slot), context.Tribe)
                    && KindOfVehicle(view, vehicles.Read(slot).Definition) == kind)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Rough ticks to make one vehicle at a standing hut (route cost only).</summary>
        public const long VehicleBuildTicks = 48 * 60;

        /// <summary>Rough ticks to get a vehicle hut built (route cost only).</summary>
        public const long HutBuildTicks = 48 * 180;

        /// <summary>
        /// Whether a <paramref name="mode"/> (Boat or Balloon) route can be had and the ticks before enough vehicles seat a
        /// smallest band (<c>bandSizeMin</c>): <see cref="VehicleBuildTicks"/> per vehicle still missing with one in service;
        /// else, with <paramref name="build"/>, a hut kind the tribe may build: that, plus <see cref="HutBuildTicks"/> while no
        /// such hut stands.
        /// </summary>
        public bool Readiness(in AiContext context, AttackMode mode, bool build, out long ticks)
        {
            ticks = 0;
            int kind = KindOf(mode);
            if (kind < 0)
            {
                return false;
            }

            // Vehicles still to make before a smallest band can sail: a balloon seats one, so four of them cost four builds.
            int per = PeoplePer(context, mode);
            int needed = (Math.Max(1, context.Parameters.Get(_ai.MilitaryParameters.BandSizeMin)) + per - 1) / per;
            int missing = Math.Max(0, needed - Fleet(context, mode));
            if (missing < needed)
            {
                ticks = missing * context.Clock.Ticks(VehicleBuildTicks);
                return true;
            }

            if (_hutOf == null)
            {
                FindHuts(context.View);
            }

            int hutType = _hutOf[kind];
            if (!build || hutType < 0 || !context.View.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(hutType)))
            {
                return false;
            }

            ticks = needed * context.Clock.Ticks(VehicleBuildTicks);
            if (!TryHut(context, hutType, out _))
            {
                ticks += context.Clock.Ticks(HutBuildTicks);
            }

            return true;
        }

        /// <summary>People one vehicle of <paramref name="mode"/> carries for a wave (<c>peoplePerBoat</c> / <c>peoplePerBalloon</c>, at least 1).</summary>
        public int PeoplePer(in AiContext context, AttackMode mode)
        {
            AiTransportParameters ids = _ai.TransportParameters;
            int per = context.Parameters.Get(ids.PeoplePerBoat);
            if (mode == AttackMode.Balloon)
            {
                per = context.Parameters.Get(ids.PeoplePerBalloon);
            }

            return Math.Max(1, per);
        }

        /// <summary>Seats free on own vehicles of <paramref name="mode"/> in service (capacity − riders).</summary>
        public int FreeSeats(in AiContext context, AttackMode mode)
        {
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            int seats = 0;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (IsFleetVehicle(view, slot, context.Tribe, mode))
                {
                    seats += Math.Max(0, view.Definitions.Vehicle(vehicles.Read(slot).Definition).Capacity - vehicles.Read(slot).Riders);
                }
            }

            return seats;
        }

        /// <summary>True when the vehicle in <paramref name="slot"/> is an own one of <paramref name="mode"/>, in service.</summary>
        public static bool IsFleetVehicle(IWorldView view, int slot, TribeId tribe, AttackMode mode) =>
            view.Entities.Vehicles.IsAliveSlot(slot) && InService(view.Entities.Vehicles.Read(slot), tribe)
            && KindOfVehicle(view, view.Entities.Vehicles.Read(slot).Definition) == KindOf(mode) && KindOf(mode) >= 0;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            _lastTick = context.Tick;
            if (!_ai.Base.HasCentre)
            {
                return;
            }

            if (_hutOf == null)
            {
                FindHuts(context.View);
            }

            for (int kind = 0; kind < Kinds; kind++)
            {
                AttackMode mode = kind == 0 ? AttackMode.Boat : AttackMode.Balloon;
                bool short_ = Fleet(context, mode) < Target(context, mode);
                if (!short_)
                {
                    StopWork(kind, context);
                    continue;
                }

                MakeVehicles(kind, context);
            }

            if (context.Parameters.Get(_ai.TransportParameters.FetchFar) != 0)
            {
                FetchFar(context);
            }
        }

        // Short of vehicles: a hut asked of Construction, or braves sent to work the one standing.
        private void MakeVehicles(int kind, in AiContext context)
        {
            int hutType = _hutOf[kind];
            if (hutType < 0 || !context.View.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(hutType)))
            {
                return;
            }

            if (!TryHut(context, hutType, out EntityId hut))
            {
                if (context.Ai.Ports.Construction is IBuildRequests construction)
                {
                    construction.Request(hutType, context.Tick + context.Clock.Ticks(RequestTicks));
                }

                return;
            }

            if (IsLive(_work[kind], context))
            {
                return;
            }

            int count = PickWorkers(context, hut);
            if (count == 0 || !context.Ai.TryCreateTask(AiTaskKind.BuildVehicle, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value,
                out AiTaskId task))
            {
                return;
            }

            context.Tasks.Get(task).TargetEntity = hut;
            for (int i = 0; i < count; i++)
            {
                context.Claims.TryClaim(_picked[i], ClaimOwner.ForTask(task));
            }

            _work[kind] = task;
        }

        private void StopWork(int kind, in AiContext context)
        {
            if (IsLive(_work[kind], context))
            {
                context.Ai.CancelTask(_work[kind]);
            }

            _work[kind] = default;
        }

        // Crewed own vehicles standing idle far away are steered home (boats to the base's nearest coast, balloons to the centre).
        private void FetchFar(in AiContext context)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            BaseLayout layout = _ai.Base;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot) || !InService(vehicles.Read(slot), context.Tribe))
                {
                    continue;
                }

                ref readonly VehicleData vehicle = ref vehicles.Read(slot);
                EntityId driver = view.Crew.Driver(slot);
                if (driver.IsNone || Riders(view, slot) != 1 || !context.Claims.IsFree(driver) || !view.Entities.Units.TryRead(driver, out int driverSlot)
                    || view.OrderQueues.Count(driverSlot) != 0 || vehicle.Movement.IsMoving
                    || layout.IsWithin(metrics, vehicle.Transform.Position, layout.DefenceRadius + FarMarginCells)
                    || !TryHome(context, KindOfVehicle(view, vehicle.Definition), out WorldCoord home)
                    || !context.Ai.TryCreateTask(AiTaskKind.FetchVehicle, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value,
                        out AiTaskId task))
                {
                    continue;
                }

                ref AiTask fetch = ref context.Tasks.Get(task);
                fetch.TargetEntity = vehicles.IdAt(slot);
                fetch.TargetPoint = home;
                fetch.ArriveCells = HomeCells;
                context.Claims.TryClaim(driver, ClaimOwner.ForTask(task));
                return; // one a think
            }
        }

        // Where a vehicle of kind waits at home: a boat at the base land mass's coast point nearest the centre on a sea (not a
        // lake: MapFacts.OpensToSea) (its water side),
        // a balloon at the centre.
        private bool TryHome(in AiContext context, int kind, out WorldCoord home)
        {
            home = HomeLand.Point(context, _ai.Base);
            if (kind != 0)
            {
                return kind > 0;
            }

            MapFacts map = context.Map;
            MapMetrics metrics = context.View.Map.Metrics;
            int own = map.LandmassOf(context.View, home);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < map.CoastCount; i++)
            {
                int distance = metrics.DistanceUnits(map.CoastAt(i).Land, home);
                if (map.CoastAt(i).Landmass == own && distance < bestDistance && map.OpensToSea(context.View, map.CoastAt(i).Water))
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            if (best < 0)
            {
                return false;
            }

            home = map.CoastAt(best).Water;
            return true;
        }

        private static bool TryHut(in AiContext context, int hutType, out EntityId hut)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Definition.Value == hutType
                    && buildings.Read(slot).Phase == BuildingPhase.Active)
                {
                    hut = buildings.IdAt(slot);
                    return true;
                }
            }

            hut = EntityId.None;
            return false;
        }

        // Idle free braves inside the defence radius, nearest the hut first.
        private int PickWorkers(in AiContext context, EntityId hut)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            BaseLayout layout = _ai.Base;
            if (!TaskUnits.TryPosition(view, hut, out WorldCoord at))
            {
                return 0;
            }

            EntityPoolView<UnitData> units = view.Entities.Units;
            int count = 0;
            while (count < WorkersPerHut)
            {
                EntityId best = EntityId.None;
                int bestDistance = int.MaxValue;
                for (int slot = 0; slot < units.HighWater; slot++)
                {
                    if (!units.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref readonly UnitData unit = ref units.Read(slot);
                    EntityId id = units.IdAt(slot);
                    int distance = metrics.DistanceUnits(unit.Transform.Position, at);
                    if (unit.Owner != context.Tribe || !LifeMachine.CanTakeOrders(in unit) || unit.InBuilding || unit.InVehicle || view.OrderQueues.Count(slot) != 0
                        || view.Definitions.Unit(unit.Definition).Role != UnitRole.Brave || !context.Claims.IsFree(id) || IsPicked(id, count)
                        || !layout.IsWithin(metrics, unit.Transform.Position, layout.DefenceRadius) || distance >= bestDistance)
                    {
                        continue;
                    }

                    bestDistance = distance;
                    best = id;
                }

                if (best.IsNone)
                {
                    break;
                }

                _picked[count++] = best;
            }

            return count;
        }

        private bool IsPicked(EntityId id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_picked[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static int Riders(IWorldView view, int vehicleSlot)
        {
            int count = 0;
            for (int seat = 0; seat < view.Crew.MaxSeats; seat++)
            {
                if (!view.Crew.At(vehicleSlot, seat).IsNone)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool IsLive(AiTaskId id, in AiContext context) =>
            context.Tasks.IsLive(id) && !context.Tasks.Get(id).IsEnded;

        private static bool InService(in VehicleData vehicle, TribeId tribe) =>
            vehicle.Owner == tribe && vehicle.Health > 0 && (vehicle.Flags & VehicleFlags.OutOfService) == 0;

        // 0 = boat, 1 = balloon, −1 = neither.
        private static int KindOf(AttackMode mode)
        {
            switch (mode)
            {
                case AttackMode.Boat:
                    return 0;
                case AttackMode.Balloon:
                    return 1;
                default:
                    return -1;
            }
        }

        private static int KindOfVehicle(IWorldView view, DefinitionIndex vehicle)
        {
            if (vehicle.Value < 0 || vehicle.Value >= view.Definitions.VehicleCount)
            {
                return -1;
            }

            return view.Definitions.Vehicle(vehicle).Flies ? 1 : 0;
        }

        // The building that makes each kind of vehicle (the first listed).
        private void FindHuts(IWorldView view)
        {
            _hutOf = new[] { -1, -1 };
            MatchDefinitions definitions = view.Definitions;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                string makes = definitions.Building(DefinitionIndex.FromInt(b)).Definition.Makes;
                if (makes == null || !definitions.TryFindVehicle(makes, out DefinitionIndex vehicle))
                {
                    continue;
                }

                int kind = KindOfVehicle(view, vehicle);
                if (kind >= 0 && _hutOf[kind] < 0)
                {
                    _hutOf[kind] = b;
                }
            }
        }

        /// <inheritdoc />
        public void EmbarkFailed(AttackMode mode, long untilTick)
        {
            int kind = KindOf(mode);
            if (kind >= 0)
            {
                _blockedUntil[kind] = Math.Max(_blockedUntil[kind], untilTick);
            }
        }

        /// <inheritdoc />
        public bool IsEmbarkBlocked(AttackMode mode, long tick)
        {
            int kind = KindOf(mode);
            return kind >= 0 && tick < _blockedUntil[kind];
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int kind = 0; kind < Kinds; kind++)
            {
                hasher.Add(_people[kind]);
                hasher.Add(_until[kind]);
                hasher.Add(_blockedUntil[kind]);
                hasher.Add(_work[kind].Value);
            }

            hasher.Add(_lastTick);
        }

        private sealed class TransportFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new TransportModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_people);
            writer.AddArray(_until);
            writer.AddArray(_blockedUntil);
            writer.Add(_work.Length);
            for (int i = 0; i < _work.Length; i++)
            {
                writer.Add(_work[i]);
            }

            writer.AddArray(_picked);
            writer.AddArray(_hutOf);
            writer.Add(_lastTick);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_people.AsSpan());
            reader.ReadArray(_until.AsSpan());
            reader.ReadArray(_blockedUntil.AsSpan());
            reader.ExpectCount(_work.Length);
            for (int i = 0; i < _work.Length; i++)
            {
                _work[i] = reader.ReadAiTaskId();
            }

            reader.ReadArray(_picked.AsSpan());
            reader.ReadArray(ref _hutOf, 1 << 24);
            _lastTick = reader.ReadLong();
        }
    }
}
