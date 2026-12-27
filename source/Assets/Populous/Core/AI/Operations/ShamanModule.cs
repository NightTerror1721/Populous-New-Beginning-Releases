using System;
using Populous.AI.Claims;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Shaman manager, first part (plan F15.9a, design module <c>shaman</c>): every 2 turns, while no task holds the
    /// shaman, it brings her home: at once (Emergency) when her health is below <c>retreatHealth</c> percent away from the base
    /// centre, and when she stands idle outside the defence radius (after a cast or a conversion trip). Both are a
    /// <see cref="AiTaskKind.Retreat"/> task to the base centre. With an army (plan F15.9c: a squad with
    /// <see cref="Squad.WithShaman"/> past its gathering) she keeps <c>standoff</c> cells behind its centre instead
    /// (<see cref="AiTaskKind.FollowArmy"/> tasks), free in between so the Spells manager casts at what is in her range. Idle
    /// at home she takes her station (plan F15.12: she never just stands about): into the own empty guard tower nearest the
    /// centre within the build radius (towers give range), else onto the highest land within <see cref="StationCells"/> of the
    /// centre. Both are plain orders with no task, so she stays free for casts and conversion trips (a cast brings her out of
    /// the tower). Cast spots and escorts come later.
    /// </summary>
    public sealed class ShamanModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new ShamanFactory();

        /// <summary>A retreat ends this close to the base centre, in cells.</summary>
        public const int HomeCells = 4;

        /// <summary>With an army she moves again once this many cells beyond <c>standoff</c> from her spot.</summary>
        public const int FollowSlackCells = 3;

        /// <summary>Half the side of the square round the base centre searched for her high station, in cells.</summary>
        public const int StationCells = 6;

        /// <summary>She is at her high station within this many cells of it.</summary>
        public const int StationSlackCells = 2;

        /// <summary>After a retreat that failed, timed out or stopped short (an unreachable centre) she is not sent home again
        /// for this long unless hurt, in ticks (30 s), and takes her station where she is.</summary>
        public const int RetreatBackoffTicks = 1440;

        /// <summary>castInitiative: an idle shaman away from home who cast this recently (60 s) and holds attack charges stays.</summary>
        public const int LingerTicks = 2880;

        /// <summary>An unanswered station order (an unreachable tower or cell) is sent again at most this often, in ticks (10 s).</summary>
        public const int StationRetryTicks = 480;

        /// <summary>A retreat that ends short of home must have brought her this many cells nearer, or she backs off.</summary>
        public const int ProgressCells = 4;

        private readonly TribeAi _ai;
        private readonly EntityId[] _her = new EntityId[1];
        private CellCoord _station;
        private long _stationTurn = long.MinValue;
        private long _retreatFailedTick = -1;
        private int _retreatFrom;
        private long _stationOrderTick; // -StationRetryTicks at the match rate (constructor)

        private ShamanModule(TribeAi ai)
        {
            _ai = ai;
            _stationOrderTick = -ai.Shared.Clock.Ticks(StationRetryTicks);
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Shaman;

        /// <summary>Her high station of the last base turn (tests).</summary>
        internal CellCoord Station => _station;

        /// <inheritdoc />
        public int PeriodTurns => 2;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            IWorldView view = context.View;
            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            LeaveWorshipForArmy(context, shaman);
            if (!layout.HasCentre || shaman.IsNone || !context.Claims.IsFree(shaman) || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord at = her.Transform.Position;
            if (her.InBuilding || her.InVehicle || !LifeMachine.CanTakeOrders(in her) || CastTaskHandler.IsCasting(in her))
            {
                return;
            }

            if (TaskUnits.IsStranded(view, shaman))
            {
                // Sent somewhere she cannot walk to (an order of hers that no task holds): free her before she wears down.
                TaskUnits.Unstick(context, shaman, AiTaskId.None);
                return;
            }

            if (context.Ai.Ports.Spells is ISpellPlanner planner && planner.IsOnSortie(context))
            {
                return; // alone at an enemy base with big charges left: Spells casts them
            }

            bool hurt = CastTaskHandler.IsHurt(in her, context);
            if (!hurt && FollowArmy(context, shaman, at))
            {
                return;
            }

            bool idle = TaskUnits.IsIdle(view, shaman);
            bool strayed = idle && !layout.IsWithin(metrics, at, layout.DefenceRadius);
            if (strayed && !hurt && Lingers(context, at))
            {
                return; // castInitiative: an enemy base round her and attack charges in hand: Spells casts, home can wait
            }
            if (!hurt && !strayed)
            {
                if (idle)
                {
                    TakeStation(context, layout, shaman, at);
                }

                return;
            }

            if (IsStranded(context, at))
            {
                // No walk home (a Retreat there left her standing at the shore for good): a bridge when one cast can join the
                // lands (the Terrain manager takes her to the cast spot), else she stays where she is.
                AskBridgeHome(context, layout, at);
                return;
            }

            if (layout.IsWithin(metrics, at, HomeCells) || (!hurt && _retreatFailedTick >= 0 && context.Tick - _retreatFailedTick < context.Clock.Ticks(RetreatBackoffTicks)))
            {
                return;
            }

            AiPriorityClass priority = AiPriorityClass.Maintenance;
            if (hurt)
            {
                priority = AiPriorityClass.Emergency;
            }

            if (!context.Ai.TryCreateTask(AiTaskKind.Retreat, priority, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            _retreatFrom = metrics.DistanceUnits(at, layout.Centre);
            ref AiTask retreat = ref context.Tasks.Get(task);
            retreat.TargetPoint = layout.Centre;
            retreat.ArriveCells = HomeCells;
            context.Claims.TryClaim(shaman, ClaimOwner.ForTask(task));
        }

        /// <summary>
        /// True when <paramref name="at"/> is on another land mass than the base centre and no live region joins them (an
        /// erosion cut her way back): she cannot walk home.
        /// </summary>
        internal static bool IsStranded(in AiContext context, WorldCoord at)
        {
            BaseLayout layout = context.Ai.Base;
            MapAnalysis.MapFacts map = context.Map;
            return layout.HasCentre && map != null && map.LandmassOf(context.View, at) >= 0 && HomeLand.Mass(context, layout) >= 0
                && !map.Reachable(context.View, at, HomeLand.Point(context, layout), MapAnalysis.MoveDomain.Foot);
        }

        // A land bridge from her land mass straight onto home's, cast from her side (a chain over islets is left to her Retreat).
        private static bool AskBridgeHome(in AiContext context, BaseLayout layout, WorldCoord at)
        {
            if (!(context.Ai.Ports.Terrain is ITerrainPlanner terrain))
            {
                return false;
            }

            MapAnalysis.MapFacts map = context.Map;
            int own = map.LandmassOf(context.View, at);
            int home = HomeLand.Mass(context, layout);
            int link = RoutePlanner.BestChain(map, context.View.Map.Metrics, at, HomeLand.Point(context, layout), own, home, out int hops, out _);
            return link >= 0 && hops == 1 && terrain.RequestRescueBridge(context, link, at);
        }

        // Idle at home: the nearest empty own guard tower within the build radius, else the high station.
        private void TakeStation(in AiContext context, BaseLayout layout, EntityId shaman, WorldCoord at)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            if (context.Tick - _stationOrderTick < context.Clock.Ticks(StationRetryTicks))
            {
                return; // she was sent and stands idle again: give the order time (no churn on an unreachable spot)
            }

            _her[0] = shaman;
            EntityId tower = NearestFreeTower(context, layout);
            if (!tower.IsNone && TaskUnits.TryPosition(view, tower, out WorldCoord door) && !SquadRunner.CanWalk(context, at, door))
            {
                tower = EntityId.None; // on another land mass than hers
            }

            if (!tower.IsNone)
            {
                context.Orders.Send(Simulation.Commands.Orders.EnterBuildingCommand.ForUnits(tower, _her, 1), AiTaskId.None);
                _stationOrderTick = context.Tick;
                return;
            }

            // Sticky: the base centre drifts as the base grows, so the station moves only once it is out of reach of the centre.
            if (_stationTurn == long.MinValue
                || (_stationTurn != layout.Turn && !layout.IsWithin(metrics, metrics.CellCenter(_station), 2 * StationCells)))
            {
                _station = HighStation(context, layout);
                _stationTurn = layout.Turn;
            }

            WorldCoord spot = metrics.CellCenter(_station);
            if (!metrics.IsWithinUnits(at, spot, StationSlackCells * MapMetrics.UnitsPerCell) && SquadRunner.CanWalk(context, at, spot))
            {
                context.Orders.Send(Simulation.Commands.Orders.MoveCommand.ForUnits(spot, _her, 1), AiTaskId.None);
                _stationOrderTick = context.Tick;
            }
        }

        /// <summary>True when <paramref name="her"/> is inside an own guard tower (her station): free for casts.</summary>
        internal static bool InStationTower(in AiContext context, in UnitData her)
        {
            if (!her.InBuilding || !context.View.Entities.Buildings.TryRead(her.Inside, out int slot))
            {
                return false;
            }

            ref readonly BuildingData data = ref context.View.Entities.Buildings.Read(slot);
            Simulation.Definitions.BuildingStats stats = context.View.Definitions.Building(data.Definition);
            return data.Owner == context.Tribe && stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training);
        }

        private EntityId NearestFreeTower(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            EntityId best = EntityId.None;
            int bestDistance = int.MaxValue;
            int reach = layout.BuildRadius - layout.Expansion; // the base's own radius, not one widened for want of spots
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData data = ref buildings.Read(slot);
                Simulation.Definitions.BuildingStats stats = view.Definitions.Building(data.Definition);
                if (data.Owner != context.Tribe || data.Phase != BuildingPhase.Active || !stats.Has(BuildingRoles.Garrison)
                    || stats.Has(BuildingRoles.Housing) || stats.Has(BuildingRoles.Training)
                    || !layout.IsWithin(metrics, data.Transform.Position, reach))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                int distance = metrics.DistanceUnits(layout.Centre, data.Transform.Position);
                if (distance < bestDistance && Simulation.Buildings.HutOccupancy.FreeRoom(view, id) > 0)
                {
                    bestDistance = distance;
                    best = id;
                }
            }

            return best;
        }

        // The highest land cell within StationCells of the centre (the centre itself when nothing is higher).
        private static CellCoord HighStation(in AiContext context, BaseLayout layout)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            CellCoord centre = metrics.CellOf(layout.Centre);
            CellCoord best = centre;
            int bestHeight = context.View.Map.Heights[centre.X, centre.Z];
            for (int dz = -StationCells; dz <= StationCells; dz++)
            {
                for (int dx = -StationCells; dx <= StationCells; dx++)
                {
                    CellCoord cell = metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    int height = context.View.Map.Heights[cell.X, cell.Z];
                    if (height > bestHeight)
                    {
                        bestHeight = height;
                        best = cell;
                    }
                }
            }

            return best;
        }

        // A wave she goes with (WithShaman) has left: she leaves a worship trip (Opportunistic) holding her, to follow it and cast.
        private void LeaveWorshipForArmy(in AiContext context, EntityId shaman)
        {
            AiTaskId task = shaman.IsNone ? AiTaskId.None : context.Claims.OwnerOf(shaman).Task;
            if (task.IsNone || !context.Tasks.IsLive(task) || context.Tasks.Get(task).Kind != AiTaskKind.Worship || !HasArmy(_ai.Squads))
            {
                return;
            }

            context.Claims.Release(shaman); // only she leaves (the worshippers stay with the trip); FollowArmy takes her next
        }

        // True while a wave she goes with is gathering, on its way or fighting.
        internal static bool HasArmy(SquadStore squads)
        {
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (squads.IsUsed(slot) && GoesWith(in squads.At(slot)))
                {
                    return true;
                }
            }

            return false;
        }

        // She goes with a wave from its gathering on (AI study 2026-12-26, P6: it left without her and she came late or never), except
        // with one that is to board: she would be left at the shore.
        private static bool GoesWith(in Squad squad) =>
            squad.WithShaman && squad.State != SquadState.Retreat && squad.State != SquadState.Done
            && (squad.State != SquadState.Gather || (squad.Mode != AttackMode.Boat && squad.Mode != AttackMode.Balloon));

        // One of her waves is at an enemy base and she holds big charges for it: Spells casts them.
        private bool Unloads(in AiContext context)
        {
            SquadStore squads = _ai.Squads;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (squads.IsUsed(slot) && (squads.At(slot).State == SquadState.Hold || squads.At(slot).State == SquadState.Engage)
                    && _ai.Ports.Spells != null && _ai.Ports.Spells.Unloads(context, in squads.At(slot)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How far behind a squad holding for its opener she stands, in cells (standoff otherwise).</summary>
        public const int HoldStandoffCells = 1;

        // With an army (a squad with WithShaman marching, regrouping, holding or fighting): keep standoff cells behind its
        // centre, towards home. True while she goes with one (nothing else to do then).
        private bool FollowArmy(in AiContext context, EntityId shaman, WorldCoord at)
        {
            SquadStore squads = _ai.Squads;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!squads.IsUsed(slot))
                {
                    continue;
                }

                ref readonly Squad squad = ref squads.At(slot);
                SquadState state = squad.State;
                if (!GoesWith(in squad))
                {
                    continue;
                }

                if (Unloads(context))
                {
                    return true; // she stands where she casts from, not back behind the wave between two casts
                }

                MapMetrics metrics = context.View.Map.Metrics;
                int standoff = context.Parameters.Get(_ai.SpellParameters.Standoff) * MapMetrics.UnitsPerCell;
                if (state == SquadState.Hold)
                {
                    standoff = HoldStandoffCells * MapMetrics.UnitsPerCell; // up to the hold line: the opener is cast from there
                }

                WorldCoord spot = Behind(metrics, squad.Centre, squad.Home, standoff);
                if (state == SquadState.Gather)
                {
                    standoff = 0;
                    spot = squad.Rally; // SquadRunner knows by this point that she comes to this wave
                }

                if (!SquadRunner.CanWalk(context, at, spot))
                {
                    // The army is over the sea (following it on foot left her stuck at the shore): she stays.
                    return false;
                }

                if (!metrics.IsWithinUnits(at, spot, standoff + (FollowSlackCells * MapMetrics.UnitsPerCell))
                    && context.Ai.TryCreateTask(AiTaskKind.FollowArmy, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    ref AiTask follow = ref context.Tasks.Get(task);
                    follow.TargetPoint = spot;
                    follow.ArriveCells = FollowSlackCells;
                    context.Claims.TryClaim(shaman, ClaimOwner.ForTask(task));
                }

                return true;
            }

            return false;
        }

        /// <summary>The point <paramref name="distance"/> world units from <paramref name="from"/> towards <paramref name="towards"/> (or <paramref name="towards"/> when closer).</summary>
        public static WorldCoord Behind(MapMetrics metrics, WorldCoord from, WorldCoord towards, int distance)
        {
            long length = metrics.DistanceUnits(from, towards);
            if (length <= distance)
            {
                return towards;
            }

            WorldOffset offset = metrics.Offset(from, towards);
            return metrics.Wrap(from + WorldOffset.FromRaw((int)((long)offset.RawX * distance / length), (int)((long)offset.RawZ * distance / length)));
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Kind != AiTaskKind.Retreat || task.Status == AiTaskStatus.Cancelled)
            {
                return; // cancelled = taken for a cast on the way home (Spells): not a failed walk
            }

            // No headway (failed, timed out or stopped short without getting ProgressCells nearer home): an unreachable centre.
            // A long walk that timed out on the way is retried at once.
            EntityId shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            if (!_ai.Base.HasCentre || !TaskUnits.TryPosition(context.View, shaman, out WorldCoord at))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            bool home = _ai.Base.IsWithin(metrics, at, ReturnTaskHandler.ArriveCells + HomeCells);
            bool headway = metrics.DistanceUnits(at, _ai.Base.Centre) <= _retreatFrom - (ProgressCells * MapMetrics.UnitsPerCell);
            if (!home && !headway)
            {
                _retreatFailedTick = context.Tick;
            }
        }

        // True when the shaman's holder is a Retreat task that is not an emergency (not hurt, only going home): Spells and
        // Economy may take her for a cast or a worship on the way (cancelling the walk; it comes back later).
        internal static bool IsWalkingHome(in AiContext context, EntityId shaman, out AiTaskId walk)
        {
            walk = context.Claims.OwnerOf(shaman).Task;
            if (walk.IsNone || !context.Tasks.IsLive(walk))
            {
                walk = AiTaskId.None;
                return false;
            }

            ref AiTask task = ref context.Tasks.Get(walk);
            if (task.Kind == AiTaskKind.Retreat && task.Class != AiPriorityClass.Emergency)
            {
                return true;
            }

            walk = AiTaskId.None;
            return false;
        }

        // A wave's opener (the shaman held by FollowArmy or a wild conversion never cast it): as CanTakeForCast with a planned
        // cast, and also from the walk after the army or a conversion of wild men.
        internal static bool CanTakeForAttackCast(in AiContext context, EntityId shaman, out AiTaskId holder)
        {
            if (CanTakeForCast(context, shaman, true, out holder))
            {
                return true;
            }

            AiTaskId task = context.Claims.OwnerOf(shaman).Task;
            if (task.IsNone || !context.Tasks.IsLive(task))
            {
                return false;
            }

            AiTaskKind kind = context.Tasks.Get(task).Kind;
            if (kind == AiTaskKind.FollowArmy || kind == AiTaskKind.ConvertWild)
            {
                holder = task;
                return true;
            }

            return false;
        }

        // True when the shaman is free, walking home (IsWalkingHome) or on a worship trip (a worship must not keep her from
        // casting at enemies or with an attack): a cast may take her, cancelling the holder (returned in holder). Once she
        // prays at the site only a planned cast (an attack's, planned true) takes her: an opportunistic one would throw away
        // the worship's progress. With castInitiative a FollowArmy holder is taken too (FollowArmy takes her back).
        internal static bool CanTakeForCast(in AiContext context, EntityId shaman, bool planned, out AiTaskId holder)
        {
            holder = AiTaskId.None;
            if (context.Claims.IsFree(shaman) || IsWalkingHome(context, shaman, out holder))
            {
                return true;
            }

            AiTaskId task = context.Claims.OwnerOf(shaman).Task;
            if (!task.IsNone && context.Tasks.IsLive(task) && context.Tasks.Get(task).Kind == AiTaskKind.Worship
                && (planned || !IsPraying(context, shaman)))
            {
                holder = task;
                return true;
            }

            // castInitiative: following an army is no reason to let a chance go; FollowArmy takes her back after.
            if (!task.IsNone && context.Tasks.IsLive(task) && context.Tasks.Get(task).Kind == AiTaskKind.FollowArmy
                && context.Parameters.Get(context.Ai.SpellParameters.CastInitiative) != 0)
            {
                holder = task;
                return true;
            }

            return false;
        }

        // castInitiative: an unhurt shaman idle away from home stays while an enemy is within SpellsModule.LingerCells, she
        // holds a charge Choose may spend and the tribe cast within LingerTicks (she is in action there); then she walks home as before. Stateless: the last cast tick is saved by Spells.
        private bool Lingers(in AiContext context, WorldCoord at) =>
            context.Parameters.Get(_ai.SpellParameters.CastInitiative) != 0 && _ai.Ports.Spells != null
            && _ai.Ports.Spells.KeepsShamanOut(context, at, context.Clock.Ticks(LingerTicks));

        // True when she prays at a worship site (inside a vault or in the worship activity).
        internal static bool IsPraying(in AiContext context, EntityId shaman)
        {
            if (!context.View.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            ref readonly UnitData her = ref context.View.Entities.Units.Read(slot);
            return her.InBuilding || her.Activity.Kind == ActivityKinds.Worship;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_station.X);
            hasher.Add(_station.Z);
            hasher.Add(_stationTurn);
            hasher.Add(_retreatFailedTick);
            hasher.Add(_retreatFrom);
            hasher.Add(_stationOrderTick);
        }

        private sealed class ShamanFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new ShamanModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_her);
            writer.Add(_station);
            writer.Add(_stationTurn);
            writer.Add(_retreatFailedTick);
            writer.Add(_retreatFrom);
            writer.Add(_stationOrderTick);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_her.AsSpan());
            _station = reader.ReadCellCoord();
            _stationTurn = reader.ReadLong();
            _retreatFailedTick = reader.ReadLong();
            _retreatFrom = reader.ReadInt();
            _stationOrderTick = reader.ReadLong();
        }
    }
}
