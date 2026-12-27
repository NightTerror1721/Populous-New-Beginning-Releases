using System;
using Populous.AI.Claims;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// A second settlement (AI study 2026-12-26, P11: on islands a tribe had nowhere left to build 91 % of the time, on the original maps
    /// 58 %). When the base is as wide as it gets and a hut finds no spot, a boat (else a balloon) takes a few braves to other land that is
    /// free, seen and has room; there they raise a tower and it is an outpost as any other: huts go round it, built by whoever is there.
    /// Everything is read from the world every time (braves abroad, the ride under way): nothing to save.
    /// </summary>
    public sealed partial class ConstructionModule
    {
        /// <summary>Braves that go (or as many as the vehicle seats).</summary>
        public const int SettlerParty = 5;

        /// <summary>Fewer than this do not go, nor start building.</summary>
        public const int SettlerMin = 2;

        /// <summary>People the tribe has at least before it settles elsewhere.</summary>
        public const int SettlerPeople = 30;

        /// <summary>Fewest coarse cells of that land (of 25) round the place: a small island will do.</summary>
        public const int SettlerRoom = 6;

        /// <summary>Fewest flat open samples round it (<see cref="SpotQuality.BuildableRoom"/>): about two huts.</summary>
        public const int SettlerBuildableRoom = 4;

        /// <summary>Longest ride, walks included, in AI turns.</summary>
        public const int SettlerTurns = 3 * ScoutTaskHandler.WalkTurns;

        // Thinks between two tries.
        private const int SettleEveryThinks = 8;

        // No spot is left at home for `hut`: true when something was done about it elsewhere.
        private bool TrySettleAbroad(in AiContext context, BaseLayout layout, int hut)
        {
            IWorldView view = context.View;
            if ((context.Turn / PeriodTurns) % SettleEveryThinks != 0 || _towerType < 0
                || !view.Definitions.Building(DefinitionIndex.FromInt(hut)).Has(BuildingRoles.Housing)
                || !view.Definitions.Building(DefinitionIndex.FromInt(_towerType)).Has(BuildingRoles.NearExempt)
                || (layout.Expansion < MaxExpansion && layout.BuildRadius < context.Parameters.Get(_ai.OperationsParameters.MaxRadius))
                || _ai.Knowledge.Own.People < SettlerPeople
                || layout.OutpostCount >= BaseLayout.MaxOutposts || OutpostLimit(context) == 0 || OutpostsBuilding(context, layout) >= context.Parameters.Get(_ai.OperationsParameters.OutpostsAtOnce))
            {
                return false;
            }

            int home = HomeLand.Mass(context, layout);
            if (home < 0 || IsFerrying(context))
            {
                return false;
            }

            GatherEnemyBases(context);
            int hutRadius = view.Definitions.Building(DefinitionIndex.FromInt(hut)).Footprint.RadiusCells(0);
            return TryFound(context, layout, home, hutRadius) || (_ai.Threats.WorstSeverity <= 0
                && (TryFerry(context, layout, home, hutRadius, AttackMode.Boat) || TryFerry(context, layout, home, hutRadius, AttackMode.Balloon)));
        }

        private bool IsFerrying(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, AiTaskKind.Ferry) && !tasks.At(slot).IsEnded)
                {
                    return true;
                }
            }

            return false;
        }

        // Braves with nothing to do on other land without an outpost: the tower goes up there.
        private bool TryFound(in AiContext context, BaseLayout layout, int home, int hutRadius)
        {
            OwnUnits own = context.Units;
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave };
            int full = -1; // land without a place, not looked over again for each of its braves
            for (int i = 0; i < own.Count; i++)
            {
                if (!own.Matches(i, in query, context.Claims))
                {
                    continue;
                }

                int land = context.Map.LandmassOf(context.View, own.At(i).Position);
                if (land < 0 || land == home || land == full || FreeBraves(context, land) < SettlerMin || HasOutpostOn(context, layout, land))
                {
                    continue;
                }

                if (!TryFreeLand(context, layout, land, -1, own.At(i).Position, hutRadius, out int cell))
                {
                    full = land;
                    continue;
                }

                NavGrid grid = MapFacts.LandLayer(context.View)?.Grid;
                CellCoord middle = context.View.Map.Metrics.CellOf(context.Map.CoarseCentre(cell));
                if (!TryRoomyAnchor(context, layout, _towerType, middle, grid, hutRadius, out CellCoord anchor))
                {
                    continue;
                }

                _site = anchor;
                _hasSite = true;
                _highSite = false;
                bool placed = TryPlace(context, layout, _towerType, false);
                _hasSite = false;
                if (placed && layout.AddOutpost(anchor))
                {
                    _outpostTick = context.Tick;
                    OutpostsPlaced++;
                    return true;
                }
            }

            return false;
        }

        // Free braves outside on one land mass.
        private static int FreeBraves(in AiContext context, int land)
        {
            OwnUnits own = context.Units;
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave, Resting = true, WoodCarriers = true };
            int count = 0;
            for (int i = 0; i < own.Count; i++)
            {
                if (own.Matches(i, in query, context.Claims) && context.Map.LandmassOf(context.View, own.At(i).Position) == land)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool HasOutpostOn(in AiContext context, BaseLayout layout, int land)
        {
            for (int i = 0; i < layout.OutpostCount; i++)
            {
                if (LandOf(context, layout.OutpostAt(i)) == land)
                {
                    return true;
                }
            }

            return false;
        }

        private static int LandOf(in AiContext context, CellCoord cell) => context.Map.LandmassOf(context.View, context.View.Map.Metrics.CellCenter(cell));

        // An outpost nobody can build at: on other land than home, with no free brave there.
        private static bool IsDeserted(in AiContext context, CellCoord outpost, int home)
        {
            int land = LandOf(context, outpost);
            return land >= 0 && home >= 0 && land != home && FreeBraves(context, land) == 0;
        }

        // The land masses with an own outpost, a bit each (the first 64).
        private static ulong Settled(in AiContext context, BaseLayout layout)
        {
            ulong settled = 0;
            for (int i = 0; i < layout.OutpostCount; i++)
            {
                int land = LandOf(context, layout.OutpostAt(i));
                settled |= land >= 0 && land < 64 ? 1UL << land : 0;
            }

            return settled;
        }

        private static bool IsIn(ulong lands, int land) => land < 64 && (lands & (1UL << land)) != 0;

        // Cells of the other land the tribe has settled (coarse cells × 16): its huts count too for how many it aims at.
        private static int SettledCells(in AiContext context, BaseLayout layout, int home)
        {
            ulong settled = Settled(context, layout);
            if (home < 64)
            {
                settled &= ~(1UL << home);
            }

            int coarse = 0;
            int[] lands = context.Map.LandmassOfCell;
            for (int i = 0; settled != 0 && i < lands.Length; i++)
            {
                coarse += lands[i] >= 0 && IsIn(settled, lands[i]) ? 1 : 0;
            }

            return coarse << (2 * MapFacts.CoarseShift);
        }

        // An own vehicle takes a party to the best free land it gets to; with none at hand one is asked for.
        private bool TryFerry(in AiContext context, BaseLayout layout, int home, int hutRadius, AttackMode mode)
        {
            if (!(context.Ai.Ports.Fleet is IFleetPlanner fleet) || fleet.IsEmbarkBlocked(mode, context.Tick)
                || !TryFreeLand(context, layout, -1, home, layout.Centre, hutRadius, out int cell, mode == AttackMode.Boat))
            {
                return false;
            }

            EntityPoolView<VehicleData> vehicles = context.View.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (ScoutingModule.HasRoom(context, slot, mode) && vehicles.Read(slot).Riders == 0
                    && PickSettlers(context, vehicles.Read(slot).Transform.Position, context.View.Definitions.Vehicle(vehicles.Read(slot).Definition).Capacity, out int count)
                    && context.Ai.TryCreateTask(AiTaskKind.Ferry, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    ref AiTask ferry = ref context.Tasks.Get(task);
                    ferry.TargetPoint = context.Map.CoarseCentre(cell);
                    ferry.TargetEntity = vehicles.IdAt(slot);
                    ferry.TimeoutTurns = SettlerTurns;
                    Claim(context, task, count);
                    return true;
                }
            }

            // One more than those that are out, taken or left on some far shore.
            if (fleet.Readiness(context, mode, true, out _))
            {
                int people = (fleet.Fleet(context, mode) * fleet.PeoplePer(context, mode)) + SettlerParty;
                fleet.RequestFleet(mode, people, context.Tick + context.Clock.Ticks(TransportModule.RequestTicks));
                return true;
            }

            return false;
        }

        // The free braves nearest to a vehicle that can walk to it, into _builders.
        private bool PickSettlers(in AiContext context, WorldCoord vehicle, int seats, out int count)
        {
            count = 0;
            if (!WalkableLand.TrySnap(context.View, vehicle, ScoutingModule.BoardingCells, out WorldCoord shore))
            {
                return false;
            }

            count = PickBuilders(context, _ai.Base, shore, Math.Min(seats, SettlerParty));
            return count >= SettlerMin;
        }

        // The coarse cell with most room for huts on land `land` (any but `home` when -1): seen, safe, far from any known enemy base and own
        // outpost, with wood near; from a boat only land of home's sea.
        private bool TryFreeLand(in AiContext context, BaseLayout layout, int land, int home, WorldCoord from, int hutRadius, out int cell, bool bySea = false)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            int found = 0;
            cell = -1;
            ulong settled = land < 0 ? Settled(context, layout) : 0;
            for (int index = 0; index < map.CellCount; index++)
            {
                int mass = map.LandmassOfCell[index];
                if (mass < 0 || IsIn(settled, mass) || (land >= 0 ? mass != land : mass == home) || (bySea && map.LandmassAt(mass).SeaGroup != map.LandmassAt(home).SeaGroup))
                {
                    continue;
                }

                WorldCoord at = map.CoarseCentre(index);
                if (!view.Visibility.IsExplored(context.Tribe, metrics.CellIndex(metrics.CellOf(at))) || NearOutpost(metrics, layout, at)
                    || NearEnemyBase(metrics, at, 0) || EconomyModule.DangerPercent(context, at) > FrontierDanger)
                {
                    continue;
                }

                int room = Room(map, metrics, at, mass);
                if (room >= SettlerRoom)
                {
                    Insert(index, (room * (long)RoomWeight) + (Math.Min(map.Wood[index], 2000) / 10)
                        - (metrics.DistanceUnits(from, at) / MapMetrics.UnitsPerCell * 4L), ref found);
                }
            }

            RankByBuildableRoom(context, MapFacts.LandLayer(view)?.Grid, found, hutRadius);
            if (found == 0 || _frontierScore[0] < SettlerBuildableRoom * 1000L)
            {
                return false;
            }

            cell = _frontier[0];
            return true;
        }
    }
}
