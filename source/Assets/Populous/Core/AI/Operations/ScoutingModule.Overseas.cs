using System;
using Populous.AI.Claims;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;
using Populous.Simulation.Visibility;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Scouting beyond the home land mass (an island tribe that finds no enemy at home). Only with no hostile base known, no
    /// threat, no wave out and the strategist not holding at home. The driver of a free balloon or boat explores in it at once,
    /// whatever is left to see at home: he costs nobody, and with every coast seen from his boat he lands and walks inland.
    /// Then, with nothing unexplored left at home (within <c>scoutRisk</c>) and cheapest first, so the defence is not weakened:
    /// a brave already on another land mass walks on there; a brave boards an empty vehicle; the Transport manager is asked for
    /// one (<c>RequestFleet</c>, one person), a boat if a coast can be seen from the sea, else a balloon; and last, with the
    /// land bridge spell fully charged, a bridge towards other land (spare mana, and a way in for the enemy too).
    /// </summary>
    public sealed partial class ScoutingModule
    {
        // A vehicle with no ground to board it from within so many cells is out of everybody's reach.
        internal const int BoardingCells = 3;

        /// <summary>After an overseas scout that failed the next waits this long, in ticks (1 min).</summary>
        public const int OverseasRetryTicks = 2880;

        /// <summary>
        /// From this tick on (8 min) a bridge to explore over does not wait for every charge of the spell (AI study 2026-12-26, P3: where no
        /// vehicle can be had the tribes never met): nothing else is left to look at.
        /// </summary>
        public const int BridgeAnywayTicks = 23040;

        /// <summary>A volcano's step counts as this many cells more than a land bridge: only when no bridge will do.</summary>
        public const int StepCells = 128;

        /// <summary>Overseas scout tasks get this many times the usual timeout (the ride).</summary>
        public const int OverseasTimeoutFactor = 3;

        private AiTaskId _overseas;
        private long _overseasFailedTick; // -OverseasRetryTicks at the match rate (constructor)

        /// <summary>Overseas scout tasks started so far (vehicle or walk on another land mass).</summary>
        public int OverseasScouts { get; private set; }

        /// <summary>Bridges asked for scouting so far.</summary>
        public int ScoutBridges { get; private set; }

        private void Overseas(in AiContext context, BaseLayout layout)
        {
            if (context.Tasks.IsLive(_overseas) || context.Tick - _overseasFailedTick < context.Clock.Ticks(OverseasRetryTicks)
                || _ai.Threats.WorstSeverity > 0 || KnowsABase(context) || AnyLive(context, AiTaskKind.Attack) || HoldsAtHome())
            {
                return;
            }

            int home = HomeLand.Mass(context, layout);
            if (home < 0 || TrySendDriver(context, layout) || HasUnexploredSafe(context, home))
            {
                return;
            }

            if (TryAbroad(context, home, out EntityId walker, out WorldCoord at, out int there)
                && ExplorationTargets.TryOnLand(context, _explored, there, at, AnyDanger, OtherTargets(context, default), out WorldCoord next))
            {
                Launch(context, next, walker, EntityId.None);
                return;
            }

            if (!TryBoardEmpty(context, layout) && !TrySendLander(context, home) && !TryAskForVehicle(context, layout, home)
                && ExplorationTargets.TryNearestAbroad(context, _explored, home, -1, layout.Centre, out WorldCoord target))
            {
                Bridge(context, layout, home, context.Map.LandmassOf(context.View, target), target);
            }
        }

        // The driver of a free own balloon, else boat, with nobody else aboard, and somewhere to look from it.
        private bool TrySendDriver(in AiContext context, BaseLayout layout)
        {
            return TrySendDriver(context, layout, AttackMode.Balloon) || TrySendDriver(context, layout, AttackMode.Boat);
        }

        private bool TrySendDriver(in AiContext context, BaseLayout layout, AttackMode mode)
        {
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!TransportModule.IsFleetVehicle(view, slot, context.Tribe, mode) || vehicles.Read(slot).Riders != 1)
                {
                    continue;
                }

                EntityId driver = view.Crew.Driver(slot);
                if (!driver.IsNone && context.Claims.IsFree(driver)
                    && TryFromVehicle(context, layout, vehicles.IdAt(slot), out _, out WorldCoord target))
                {
                    Launch(context, target, driver, vehicles.IdAt(slot));
                    return true;
                }
            }

            return false;
        }

        // The free brave nearest to an own balloon, else boat, nobody drives (or whose riders are all free): he may be its last driver, left
        // on a far shore. A vehicle nobody can walk to is of no use.
        private bool TryBoardEmpty(in AiContext context, BaseLayout layout)
        {
            return TryBoardEmpty(context, layout, AttackMode.Balloon) || TryBoardEmpty(context, layout, AttackMode.Boat);
        }

        private bool TryBoardEmpty(in AiContext context, BaseLayout layout, AttackMode mode)
        {
            EntityPoolView<VehicleData> vehicles = context.View.Entities.Vehicles;
            for (int slot = 0; CanBoard(context, mode) && slot < vehicles.HighWater; slot++)
            {
                if (HasRoom(context, slot, mode) && TryDriverFor(context, vehicles.Read(slot).Transform.Position, out EntityId brave)
                    && TryFromVehicle(context, layout, vehicles.IdAt(slot), out _, out WorldCoord target))
                {
                    Launch(context, target, brave, vehicles.IdAt(slot));
                    return true;
                }
            }

            return false;
        }

        // With every coast of its sea seen, a boat takes its driver, else the brave nearest to it, ashore on unexplored land: a base inland is
        // seen from no coast, and the first who landed may have died.
        private bool TrySendLander(in AiContext context, int home)
        {
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!TransportModule.IsFleetVehicle(view, slot, context.Tribe, AttackMode.Boat))
                {
                    continue;
                }

                WorldCoord at = vehicles.Read(slot).Transform.Position;
                EntityId lander = view.Crew.Driver(slot);
                bool ready = vehicles.Read(slot).Riders == 1 && !lander.IsNone && context.Claims.IsFree(lander);
                if (!ready)
                {
                    ready = CanBoard(context, AttackMode.Boat) && HasRoom(context, slot, AttackMode.Boat) && TryDriverFor(context, at, out lander);
                }

                if (ready && TryShoreAbroad(context, home, at, out WorldCoord shore) && Launch(context, shore, lander, vehicles.IdAt(slot)))
                {
                    context.Tasks.Get(_overseas).Tours = false; // one way
                    return true;
                }
            }

            return false;
        }

        // The unexplored land of the base's sea nearest to a boat.
        private bool TryShoreAbroad(in AiContext context, int home, WorldCoord boat, out WorldCoord shore) =>
            ExplorationTargets.TryNearestAbroad(context, _explored, home, context.Map.LandmassAt(home).SeaGroup, boat, out shore);

        private static bool TryDriverFor(in AiContext context, WorldCoord vehicle, out EntityId found)
        {
            found = EntityId.None;
            if (!WalkableLand.TrySnap(context.View, vehicle, BoardingCells, out WorldCoord shore))
            {
                return false;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            OwnUnits own = context.Units;
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave };
            int nearest = int.MaxValue;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                int distance = metrics.DistanceUnits(unit.Position, shore);
                if (distance < nearest && own.Matches(i, in query, context.Claims)
                    && context.Map.Reachable(context.View, unit.Position, shore, MoveDomain.Foot))
                {
                    nearest = distance;
                    found = unit.Id;
                }
            }

            return !found.IsNone;
        }

        private static bool CanBoard(in AiContext context, AttackMode mode) =>
            !(context.Ai.Ports.Fleet is IFleetPlanner fleet) || !fleet.IsEmbarkBlocked(mode, context.Tick);

        // Nobody could get aboard: the same vehicle would fail again a minute later, for ever. Other ways are tried meanwhile.
        private static void BoardingFailed(in AiContext context, EntityId vehicle)
        {
            if (!(context.Ai.Ports.Fleet is IFleetPlanner fleet) || !context.View.Entities.Vehicles.TryRead(vehicle, out int slot))
            {
                return;
            }

            bool flies = TransportModule.IsFleetVehicle(context.View, slot, context.Tribe, AttackMode.Balloon);
            AttackMode mode = flies ? AttackMode.Balloon : AttackMode.Boat;
            fleet.EmbarkFailed(mode, context.Tick + context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkRetryDelay));
        }

        // Nobody has a boat (with a coast to see or to land on) or a balloon to explore in: one is asked for while the tribe can make it.
        private bool TryAskForVehicle(in AiContext context, BaseLayout layout, int home)
        {
            if (!(context.Ai.Ports.Fleet is IFleetPlanner fleet))
            {
                return false;
            }

            bool sea = TryCoast(context, layout, layout.Centre, false, out _) || TryShoreAbroad(context, home, layout.Centre, out _);
            return TryAsk(context, fleet, home, AttackMode.Boat, sea)
                || TryAsk(context, fleet, home, AttackMode.Balloon, TryFromAir(context, layout.Centre, out _));
        }

        private static bool TryAsk(in AiContext context, IFleetPlanner fleet, int home, AttackMode mode, bool useful)
        {
            if (!useful || !fleet.Readiness(context, mode, true, out _))
            {
                return false;
            }

            CountFleet(context, home, mode, out int atHand, out int outOfReach);
            if (atHand > 0)
            {
                return false; // it is not a vehicle that is missing
            }

            int people = (outOfReach * fleet.PeoplePer(context, mode)) + 1; // those nobody can get to do not count
            fleet.RequestFleet(mode, people, context.Tick + context.Clock.Ticks(TransportModule.RequestTicks));
            return true;
        }

        // Own vehicles of mode the tribe can use, and those left by a shore away from home with no free brave there.
        private static void CountFleet(in AiContext context, int home, AttackMode mode, out int atHand, out int outOfReach)
        {
            EntityPoolView<VehicleData> vehicles = context.View.Entities.Vehicles;
            atHand = 0;
            outOfReach = 0;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!TransportModule.IsFleetVehicle(context.View, slot, context.Tribe, mode))
                {
                    continue;
                }

                WorldCoord at = vehicles.Read(slot).Transform.Position;
                bool reached = vehicles.Read(slot).Riders > 0 || TryDriverFor(context, at, out _)
                    || (WalkableLand.TrySnap(context.View, at, BoardingCells, out WorldCoord shore) && context.Map.LandmassOf(context.View, shore) == home);
                atHand += reached ? 1 : 0;
                outOfReach += reached ? 0 : 1;
            }
        }

        // Where the driver of vehicle learns most from where it is: any land from a balloon, the coasts of the base's sea from a boat.
        private bool TryFromVehicle(in AiContext context, BaseLayout layout, EntityId vehicle, out WorldCoord from, out WorldCoord target)
        {
            from = default;
            target = default;
            if (!context.View.Entities.Vehicles.TryRead(vehicle, out int slot))
            {
                return false;
            }

            from = context.View.Entities.Vehicles.Read(slot).Transform.Position;
            return TransportModule.IsFleetVehicle(context.View, slot, context.Tribe, AttackMode.Balloon)
                ? TryFromAir(context, from, out target)
                : TryCoast(context, layout, from, true, out target);
        }

        // With every coast of its sea seen, the driver of a boat lands by the nearest unexplored land and leaves it (the tour ends there; from
        // then on he is a brave abroad).
        private bool TryLand(in AiContext context, BaseLayout layout, in AiTask tour, out WorldCoord target)
        {
            target = default;
            int home = HomeLand.Mass(context, layout);
            return tour.Id == _overseas && home >= 0 && !KnowsABase(context) && context.View.Entities.Vehicles.TryRead(tour.TargetEntity, out int slot)
                && TransportModule.IsFleetVehicle(context.View, slot, context.Tribe, AttackMode.Boat)
                && TryShoreAbroad(context, home, context.View.Entities.Vehicles.Read(slot).Transform.Position, out target);
        }

        private bool TryFromAir(in AiContext context, WorldCoord from, out WorldCoord target) =>
            ExplorationTargets.TryOnLand(context, _explored, ExplorationTargets.AnyLand, from, AnyDanger, ReadOnlySpan<WorldCoord>.Empty, out target);

        private bool TryCoast(in AiContext context, BaseLayout layout, WorldCoord from, bool aboard, out WorldCoord target)
        {
            int home = HomeLand.Mass(context, layout);
            target = default;
            return home >= 0 && ExplorationTargets.TryFromSea(context, _explored, context.Map.LandmassAt(home).SeaGroup, from, aboard, out target);
        }

        // The last resort: a land bridge towards the target's land mass (or another there is a way to), with every charge of the spell held or
        // from BridgeAnywayTicks on.
        private void Bridge(in AiContext context, BaseLayout layout, int home, int mass, WorldCoord target)
        {
            if (mass < 0 || !(context.Ai.Ports.Terrain is ITerrainPlanner terrain) || !(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            int spell = terrain.BridgeSpell(context, spells);
            if (spell < 0 || (context.Tick < context.Clock.Ticks(BridgeAnywayTicks) && !SpellsModule.IsFull(context.View, context, spell)))
            {
                return;
            }

            WorldCoord start = HomeLand.Point(context, layout);
            int link = RoutePlanner.BestChain(context.Map, context.View.Map.Metrics, start, target, home, mass, out _, out _);
            if (link < 0 || terrain.IsBridgeFailed(context.Map.LinkAt(link).To, context.Tick) || !SeesAcross(context, in context.Map.LinkAt(link)))
            {
                link = OtherLink(context, terrain, home, start);
                if (link < 0)
                {
                    return;
                }

                target = context.Map.LinkAt(link).Target;
            }

            if (terrain.RequestBridge(context, link, target))
            {
                ScoutBridges++;
            }
        }

        // The nearest land mass with something to explore one land bridge away or, failing that, a volcano's step into the water towards it; -1
        // when there is none.
        private int OtherLink(in AiContext context, ITerrainPlanner terrain, int home, WorldCoord start)
        {
            MapFacts map = context.Map;
            MapMetrics metrics = context.View.Map.Metrics;
            int best = -1;
            int nearest = int.MaxValue;
            bool steps = context.Parameters.Get(_ai.MilitaryParameters.RoutePlanning) >= RoutePlanner.RaisePlanning; // as its waves
            for (int i = 0; i < map.LinkCount; i++)
            {
                ref readonly TerrainLink link = ref map.LinkAt(i);
                bool step = steps && link.Kind == TerrainLinkKind.RaiseStep;
                if ((!step && link.Kind != TerrainLinkKind.LandBridge) || link.NeedsTower || link.From != home || terrain.IsBridgeFailed(link.To, context.Tick)
                    || !SeesAcross(context, in link))
                {
                    continue;
                }

                int away = metrics.DistanceUnits(start, link.Cast) + metrics.DistanceUnits(link.Cast, link.Target);
                away += step ? StepCells * MapMetrics.UnitsPerCell : 0;
                if (away < nearest && HasUnexplored(map, link.To))
                {
                    nearest = away;
                    best = i;
                }
            }

            return best;
        }

        // Nobody casts into the dark: the far shore of the link is explored, or the shaman sees it from where she casts.
        private static bool SeesAcross(in AiContext context, in TerrainLink link)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            CellCoord far = metrics.CellOf(link.Target);
            if (view.Visibility.IsExplored(context.Tribe, far))
            {
                return true;
            }

            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            int sight = view.Definitions.Unit(view.Entities.Units.Read(slot).Definition).Combat.SightCells;
            int height = new TerrainSampler(view.Map).HeightAt(link.Cast);
            int radius = VisibilitySystem.RadiusAt(sight, height, view.Definitions.Source.Economy.Visibility);
            return metrics.IsWithinUnits(link.Cast, link.Target, radius * MapMetrics.UnitsPerCell);
        }

        private bool HasUnexplored(MapFacts map, int mass)
        {
            for (int index = 0; index < map.CellCount; index++)
            {
                if (map.LandmassOfCell[index] == mass && !_explored.Has(index))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Launch(in AiContext context, WorldCoord target, EntityId unit, EntityId vehicle)
        {
            _tourists[0] = unit;
            if (!TryTour(context, target, TribeId.Neutral, vehicle, _tourists.AsSpan(0, 1), out AiTaskId task))
            {
                return false;
            }

            _overseas = task;
            OverseasScouts++;
            return true;
        }

        // True if land mass mass has a coarse cell not yet explored that a scout would go to (danger within scoutRisk): a
        // place too dangerous for scouts (a tower, wild animals) does not keep the tribe at home for ever.
        private bool HasUnexploredSafe(in AiContext context, int mass)
        {
            MapFacts map = context.Map;
            int risk = context.Parameters.Get(_ai.OperationsParameters.ScoutRisk);
            for (int index = 0; index < map.CellCount; index++)
            {
                if (map.LandmassOfCell[index] == mass && !_explored.Has(index) && EconomyModule.DangerPercent(context, map.CoarseCentre(index)) <= risk)
                {
                    return true;
                }
            }

            return false;
        }

        // A free idle own brave standing on a land mass other than home (a scout that landed there).
        private static bool TryAbroad(in AiContext context, int home, out EntityId found, out WorldCoord at, out int mass)
        {
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave, WoodCarriers = true };
            OwnUnits own = context.Units;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (!own.Matches(i, in query, context.Claims))
                {
                    continue;
                }

                int on = context.Map.LandmassOf(context.View, unit.Position);
                if (on >= 0 && on != home)
                {
                    found = unit.Id;
                    at = unit.Position;
                    mass = on;
                    return true;
                }
            }

            found = EntityId.None;
            at = default;
            mass = -1;
            return false;
        }

        // The vehicle in slot is an own one of mode in service, with a free seat and every rider free (the hut's driver).
        internal static bool HasRoom(in AiContext context, int slot, AttackMode mode)
        {
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            if (!TransportModule.IsFleetVehicle(view, slot, context.Tribe, mode)
                || view.Definitions.Vehicle(vehicles.Read(slot).Definition).Capacity <= vehicles.Read(slot).Riders)
            {
                return false;
            }

            for (int seat = 0; seat < view.Crew.MaxSeats; seat++)
            {
                EntityId rider = view.Crew.At(slot, seat);
                if (!rider.IsNone && !context.Claims.IsFree(rider))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AnyLive(in AiContext context, AiTaskKind kind)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == kind && !tasks.At(slot).IsEnded)
                {
                    return true;
                }
            }

            return false;
        }

        private void AppendOverseasTo(ref StateHasher hasher)
        {
            hasher.Add(_overseas.Value);
            hasher.Add(_overseasFailedTick);
            hasher.Add(OverseasScouts);
            hasher.Add(ScoutBridges);
        }
    }
}
