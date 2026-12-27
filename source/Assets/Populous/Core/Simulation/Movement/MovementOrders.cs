using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The one entry point of movement (plan F7.7): every order, debug walk and later behaviour starts and stops movers
    /// here. Begin rolls the speed, sets the goals (a vessel's goal on land or in the coast band becomes the nearest shore
    /// node of its sea, D14), gives air movers a direct route and queues a route request for surface movers, who start
    /// moving at once (D11).
    /// </summary>
    public static class MovementOrders
    {
        private const int ShoreSearchRing = 64;

        // The shaman ordered next to where she stands turns to the click for 4 turns.
        private const int NearOrderFaceTurns = 4;

        /// <summary>
        /// Sends the mover <paramref name="id"/> to <paramref name="goal"/>. With <paramref name="exact"/> a person walks to
        /// the point itself (the nearest walkable cell's centre only when the point is not walkable) and takes no waiting
        /// space there (plan F8.4). False when it is not a live mover.
        /// </summary>
        public static bool Begin(World world, EntityId id, WorldCoord goal, long tick, bool exact = false)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            MovementStats stats = pool.Stats(slot);
            ReleaseRoute(world, id, ref m);
            Arrival.ReleaseSlot(world, id, ref m, tick);
            world.Formations.Leave(id, ref m);
            goal = world.Map.Metrics.Wrap(goal);
            m.RequestedGoal = goal;
            m.RepathCount = 0;
            m.Exact = exact;
            m.ThroughWalls = false;
            m.WallsOf = 0;
            m.ExitFirst = false;
            if (pool.Kind == EntityKind.Unit && TryBuildingEntrance(world, pool.Transform(slot).Position, out WorldCoord door))
            {
                // Standing inside a building's body (a person who just came out): first straight to its door, then the route
                // (the original's navigation starts at the entrance, plan F9.17).
                StartStraight(world, pool, slot, ref m, stats, door, tick, true);
                return true;
            }

            Start(world, pool, slot, id, ref m, stats, goal, tick, true);
            return true;
        }

        /// <summary>
        /// A straight walk to <paramref name="goal"/>, no route. With <paramref name="throughWalls"/> building cells do not
        /// block it (plan F9.17: into a building toward its spawn point); without, it is the pre-fight walker's walk to the
        /// other fighter. <paramref name="onlyBuildingSlot"/> (≥ 0) limits the crossing to that one building's cells. False
        /// when <paramref name="id"/> is not a live mover.
        /// </summary>
        public static bool BeginStraight(World world, EntityId id, WorldCoord goal, long tick, bool throughWalls = true, int onlyBuildingSlot = -1)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            ReleaseRoute(world, id, ref m);
            Arrival.ReleaseSlot(world, id, ref m, tick);
            world.Formations.Leave(id, ref m);
            m.RequestedGoal = world.Map.Metrics.Wrap(goal);
            m.RepathCount = 0;
            m.Exact = true;
            StartStraight(world, pool, slot, ref m, pool.Stats(slot), m.RequestedGoal, tick, false);
            m.ThroughWalls = throughWalls;
            m.WallsOf = throughWalls ? onlyBuildingSlot + 1 : 0;
            return true;
        }

        // The original turns the person to the target at once and walks it in a pure straight line: no gradual turn, no route.
        private static void StartStraight(World world, IMoverPool pool, int slot, ref MoverState m, MovementStats stats, WorldCoord goal,
            long tick, bool exitFirst)
        {
            ref EntityTransform place = ref pool.Transform(slot);
            WorldOffset toward = world.Map.Metrics.Offset(place.Position, goal);
            if (toward.RawX != 0 || toward.RawZ != 0)
            {
                Angle heading = Angle.Atan2(toward);
                m.MoveHeading = heading;
                m.BodyHeading = heading;
                m.MoveTurn = 0;
                m.BodyTurn = 0;
                pool.Move(slot, place.Position, place.Altitude, heading, tick);
            }

            m.Goal = goal;
            m.GoalUnreached = false;
            m.Approach = false;
            m.FaceTicks = 0;
            m.Waypoint = 0;
            m.StuckTicks = 0;
            m.ThroughWalls = true;
            m.WallsOf = 0;
            m.ExitFirst = exitFirst;
            m.Route = RouteRef.Direct;
            m.Status = MoveStatus.Following;
            RollSpeed(world, ref m, stats); // the original re-rolls the walk speed
            pool.SetMoving(slot, true, tick);
        }

        /// <summary>
        /// The door of the live building whose body covers the cell of <paramref name="position"/>, when there is one: where a
        /// person inside it comes out, and where a walk to a point inside it ends.
        /// </summary>
        public static bool TryBuildingEntrance(World world, WorldCoord position, out WorldCoord door)
        {
            door = default;
            if (!TryBuildingBodyAt(world, position, out int slot))
            {
                return false;
            }

            Buildings.BuildingPoints.DoorPoints(world.Entities, world.Entities.Buildings.IdAt(slot), out door, out _);
            return true;
        }

        /// <summary>
        /// The slot of the live building whose body covers the cell of <paramref name="position"/> (also one just turned into its
        /// upgrade's site, or collapsing), when there is one.
        /// </summary>
        public static bool TryBuildingBodyAt(World world, WorldCoord position, out int slot)
        {
            CellCoord cell = world.Map.Metrics.CellOf(position);
            return world.Footprints.TryGetBuilding(cell, out slot) && (world.Footprints[cell].Flags & FootprintCellFlags.Body) != 0
                && world.Entities.Buildings.IsAliveSlot(slot);
        }

        /// <summary>Stops the mover where it is. False when it is not a live mover.</summary>
        public static bool Stop(World world, EntityId id, long tick)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            ReleaseRoute(world, id, ref m);
            Arrival.ReleaseSlot(world, id, ref m, tick);
            world.Formations.Leave(id, ref m);
            m.ThroughWalls = false;
            m.WallsOf = 0;
            m.ExitFirst = false;
            m.Gliding = false;
            m.Status = MoveStatus.Idle;
            m.Speed = 0;
            m.GoalUnreached = false;
            m.Exact = false;
            pool.SetMoving(slot, false, tick);
            return true;
        }

        /// <summary>
        /// A standing mover turns its body toward <paramref name="heading"/> at its turn rate for <paramref name="turns"/>
        /// turns (the locomotion does the turning; plan F8, D5, D6). A walk started meanwhile cancels it. False when
        /// <paramref name="id"/> is not a live mover.
        /// </summary>
        public static bool Face(World world, EntityId id, Core.Mathematics.Angle heading, int turns)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            Face(ref pool.Mover(slot), heading, turns, pool.Stats(slot));
            return true;
        }

        /// <summary>
        /// Turns a standing mover to <paramref name="heading"/> at once, with no turn rate. False when it has no mover.
        /// </summary>
        public static bool TurnNow(World world, EntityId id, Core.Mathematics.Angle heading, long tick)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            m.MoveHeading = heading;
            m.FaceHeading = heading;
            m.BodyHeading = heading;
            m.FaceTicks = 0;
            ref EntityTransform transform = ref pool.Transform(slot);
            pool.Move(slot, transform.Position, transform.Altitude, heading, tick);
            return true;
        }

        private static void Face(ref MoverState m, Core.Mathematics.Angle heading, int turns, MovementStats stats)
        {
            m.MoveHeading = heading;
            m.FaceHeading = heading;
            m.FaceTicks = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, turns * stats.TicksPerTurn));
        }

        // The shaman's stop-near case of Start (she stays where she is, no route): no coast shift then.
        private static bool NearStop(World world, IMoverPool pool, int slot, MovementStats stats, WorldCoord goal, NavLayer layer)
        {
            if (stats.Arrival != ArrivalRule.StopNear)
            {
                return false;
            }

            WorldCoord at = pool.Transform(slot).Position;
            WorldOffset d = world.Map.Metrics.Offset(at, goal);
            int near = world.Entities.Definitions.Source.Arrival.StopNearUnits << WorldCoord.SubUnitBits;
            return Math.Abs(d.RawX) < near && Math.Abs(d.RawZ) < near && layer.Grid.IsUsable(world.Navigation.Metrics.NodeOf(at));
        }

        /// <summary>Asks again from where the mover is, toward the same goal (stale path, stuck, refine, retry).</summary>
        internal static void Request(World world, EntityId id, ref MoverState m, MovementStats stats, TribeId owner, PathRequestKind kind)
        {
            if (stats.LayerIndex < 0)
            {
                return;
            }

            int goalNode = world.Navigation.Metrics.NodeOf(m.Goal);
            if (kind != PathRequestKind.Refine && m.GoalUnreached)
            {
                goalNode = world.Navigation.Metrics.NodeOf(m.RequestedGoal);
            }

            world.Paths.Request(id, stats.LayerIndex, kind, goalNode, m.Approach, owner);
        }

        /// <summary>Releases the mover's stored path and drops its pending request.</summary>
        internal static void ReleaseRoute(World world, EntityId id, ref MoverState m)
        {
            if (!m.Route.IsNone && !m.Route.IsDirect)
            {
                world.Navigation[m.Route.Layer].Store.Release(m.Route.Path);
            }

            m.Route = RouteRef.None;
            world.Paths.Cancel(id);
        }

        /// <summary>Picks the mover's cruise speed for a new walk: its base speed plus a random share of the jitter.</summary>
        internal static void RollSpeed(World world, ref MoverState m, MovementStats stats)
        {
            int jitter = stats.BaseSpeed * stats.Profile.SpeedJitterPercent / 100;
            m.CruiseSpeed = stats.BaseSpeed + (jitter > 0 ? world.Rng.NextInt(jitter + 1) : 0);
            if (!stats.Profile.Accelerates)
            {
                m.Speed = m.CruiseSpeed;
            }
        }

        // Nodes searched round a goal that is not usable ground (a tree, a wall edge) for the ground round it.
        private const int GoalNudgeNodes = 4;

        /// <summary>
        /// True when the tribe person in <paramref name="slot"/> cannot walk to <paramref name="goal"/>: the goal (or, when it
        /// is not walkable ground, the nearest walkable cell within 32 cells) is in another land region than where it stands
        /// (the original's NAVIGATION_FAILED). Wild people and creatures keep walking to the closest point. Standing off usable
        /// ground (a steep band, a slope edge) it counts from where its escape walk takes it, the goal's land first
        /// (<see cref="StartResolver"/>; a person on a slope walks off, it is not trapped).
        /// </summary>
        internal static bool CannotWalkTo(World world, IMoverPool pool, int slot, NavLayer layer, WorldCoord goal)
        {
            ref UnitData unit = ref world.Entities.Units.AtSlot(slot);
            if (!Units.NavFailed.AppliesTo(world, in unit))
            {
                return false;
            }

            NavMetrics metrics = world.Navigation.Metrics;
            WorldCoord at = ShoreLand.ShiftInland(world.Map, pool.Transform(slot).Position);
            int to = metrics.NodeOf(goal);
            int nearGoal = layer.Grid.IsUsable(to) ? to : layer.NearestUsable(to, GoalNudgeNodes); // the ground round a tree counts
            int from = layer.Starts.Resolve(metrics.NodeOf(at), nearGoal >= 0 ? layer.Regions.RegionOf(nearGoal) : 0);
            if (from < 0)
            {
                return false; // nowhere usable round it (knocked into a hole): the planner decides
            }

            if (!layer.Grid.IsUsable(to))
            {
                to = nearGoal >= 0 && layer.Regions.AreConnected(from, nearGoal) ? nearGoal : metrics.NodeOf(Arrival.WalkableCellCentre(world, layer, at, goal));
            }

            return !layer.Regions.AreConnected(from, to);
        }

        /// <summary>
        /// A tribe person's ordered walk gave up (stuck or no route, <see cref="MoveStatus.Failed"/>): it stands lost like an
        /// order to a place it cannot reach (the original: JNAV giving up enters state 33; navigation stalls C7). False when it
        /// is not a mover.
        /// </summary>
        internal static bool LoseAfterFailure(World world, EntityId id, long tick)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot) || pool.Kind != EntityKind.Unit)
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            NavLayer layer = world.Navigation[pool.Stats(slot).LayerIndex];
            ReleaseRoute(world, id, ref m);
            Arrival.ReleaseSlot(world, id, ref m, tick);
            m.Goal = m.RequestedGoal;
            StandLost(world, pool, slot, id, ref m, layer, false, tick);
            return true;
        }

        // It stands where it is, no route (in the original: speed 0, path dropped). The counter goes on from where it was while
        // the unit has not walked out of the cell it started in (option A: the original starts over on any new order, so an AI
        // re-ordering a trapped unit kept it alive for ever; navigation stalls C6).
        private static void StandLost(World world, IMoverPool pool, int slot, EntityId id, ref MoverState m, NavLayer layer, bool same, long tick)
        {
            m.Status = MoveStatus.Unreachable;
            m.Speed = 0;
            m.RegionsVersion = layer.Regions.Version;
            pool.SetMoving(slot, false, tick);
            ref UnitData unit = ref world.Entities.Units.AtSlot(slot);
            Units.NavFailed.Anchor(world, ref unit, pool.Transform(slot).Position);

            if (unit.Pose != UnitPose.Lost && unit.Life != Units.UnitLife.Dying)
            {
                UnitPoses.Set(ref unit, UnitPose.Lost, tick); // at once: no standing frame in between
            }

            Units.NavFailed.Entered(world, id, in unit, !same, tick);
        }

        internal static void Start(World world, IMoverPool pool, int slot, EntityId id, ref MoverState m, MovementStats stats, WorldCoord goal,
            long tick, bool rollSpeed)
        {
            bool wasLost = m.Status == MoveStatus.Unreachable;
            WorldCoord lostGoal = m.Goal;
            m.Goal = goal;
            m.GoalUnreached = false;
            m.Approach = false;
            m.FaceTicks = 0;
            m.Waypoint = 0;
            m.StuckTicks = 0;
            m.RefineAsked = false;
            m.Gliding = false;
            if (rollSpeed)
            {
                RollSpeed(world, ref m, stats);
            }

            if (stats.Domain == MovementDomain.Air)
            {
                m.Route = RouteRef.Direct;
                m.Status = MoveStatus.Following;
                pool.SetMoving(slot, true, tick);
                return;
            }

            NavLayers layers = world.Navigation;
            NavLayer layer = layers[stats.LayerIndex];
            bool nearStop = stats.Domain == MovementDomain.Land && pool.Kind == EntityKind.Unit && NearStop(world, pool, slot, stats, goal, layer);
            if (stats.Domain == MovementDomain.Land && rollSpeed && pool.Kind == EntityKind.Unit && !nearStop)
            {
                // A goal on a coast cell moves one cell inland and becomes the person's goal: routes never end on the coast.
                WorldCoord inland = ShoreLand.ShiftInland(world.Map, goal);
                if (inland != goal)
                {
                    m.Goal = m.RequestedGoal = goal = inland;
                }
            }

            if (stats.Domain == MovementDomain.Land && pool.Kind == EntityKind.Unit && !(rollSpeed && nearStop) && CannotWalkTo(world, pool, slot, layer, goal))
            {
                // Tested on the goal itself: the snap below would pick the nearest cell of its own land (the far shore's
                // closest point on this side), which it could walk to for nothing.
                m.Goal = goal;
                StandLost(world, pool, slot, id, ref m, layer, wasLost && lostGoal == goal, tick);
                return;
            }

            if (stats.Domain == MovementDomain.Land && rollSpeed && m.Exact)
            {
                // An exact walk keeps its point when it is walkable ground (plan F8.4).
                WorldCoord from = pool.Transform(slot).Position;
                if (!layer.Grid.IsUsable(layers.Metrics.NodeOf(goal)))
                {
                    m.Goal = goal = Arrival.WalkableCellCentre(world, layer, from, goal);
                }
            }
            else if (stats.Domain == MovementDomain.Land && rollSpeed)
            {
                // People (both originals): the shaman ordered within 568 units (each axis) of where she stands, on walkable
                // ground, stays there; everyone else walks to the centre of the goal's cell, or of the nearest walkable cell
                // within 32 cells.
                WorldCoord at = pool.Transform(slot).Position;
                WorldOffset d = world.Map.Metrics.Offset(at, goal);
                int near = world.Entities.Definitions.Source.Arrival.StopNearUnits << WorldCoord.SubUnitBits;
                if (stats.Arrival == ArrivalRule.StopNear && Math.Abs(d.RawX) < near && Math.Abs(d.RawZ) < near
                    && layer.Grid.IsUsable(layers.Metrics.NodeOf(at)))
                {
                    m.Goal = at;
                    m.Status = MoveStatus.Idle;
                    m.Speed = 0;
                    pool.SetMoving(slot, false, tick);
                    if (d.RawX != 0 || d.RawZ != 0)
                    {
                        // She turns to face the clicked point (as in the 1.5 when clicked near her).
                        Face(ref m, Core.Mathematics.Angle.Atan2(d), NearOrderFaceTurns, stats);
                    }

                    if (pool.Kind == EntityKind.Unit)
                    {
                        // The original sets her standing animation again (then the static substate of WAIT_AT_POINT): the
                        // animation starts over, the small "I'm here" gesture.
                        UnitPoses.Restart(ref world.Entities.Units.AtSlot(slot), tick);
                    }

                    return;
                }

                m.Goal = goal = Arrival.WalkableCellCentre(world, layer, at, goal);
            }

            int goalNode = layers.Metrics.NodeOf(goal);
            if (layer.Definition.Medium == NavMedium.Water && !layer.Grid.IsUsable(goalNode))
            {
                int from = layers.Metrics.NodeOf(pool.Transform(slot).Position);
                int shore = layer.Regions.ClosestShoreNode(from, goalNode, ShoreSearchRing);
                if (shore >= 0)
                {
                    m.Approach = true;
                    m.Goal = layers.Metrics.CenterOf(shore);
                    goalNode = shore;
                }
            }

            world.Paths.Request(id, stats.LayerIndex, PathRequestKind.New, goalNode, m.Approach, pool.Owner(slot));
            m.Status = MoveStatus.WaitingForRoute;
            pool.SetMoving(slot, true, tick);
        }
    }
}
