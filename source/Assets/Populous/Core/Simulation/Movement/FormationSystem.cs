using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// <c>movers.formations</c> (research Movement §6), before the locomotion. A group forms 24 turns into the walk; its point
    /// follows the first member's route at the group's pace (first member's base × 17/16). Once per turn: members whose own
    /// route turns away (waypoint over 567 units away and at least 114 steps off) or who are more than 2,048 units from their
    /// place leave; the others move forward into free places; under 2 members, or within 16 cells of the goal, the group ends.
    /// A member within 72 units (each axis) of its place walks at the pace while the first member is in place too, else it
    /// waits; one farther away catches up at its own base × 3/2. Every 24 + rand(8) turns a 1-in-8 chance switches the rows to
    /// the wedge for 64 turns.
    /// </summary>
    public sealed class FormationSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "movers.formations";

        // The route's look-ahead (the locomotion's): the point turns to the next waypoint within this distance.
        private const int LookAheadUnits = 96;

        private readonly World _world;

        /// <summary>Formations of <paramref name="world"/>.</summary>
        public FormationSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <summary>
        /// The place a member walks to instead of its route (locomotion step 1), clamped to walkable ground: the place,
        /// else the formation point; false when the mover walks its own route.
        /// </summary>
        internal static bool TryPlaceTarget(World world, in MoverState m, out WorldCoord target)
        {
            target = default;
            if (m.Formation == 0 || m.Status != MoveStatus.Following)
            {
                return false;
            }

            Formations formations = world.Formations;
            int f = m.Formation - 1;
            if (!formations.IsAlive(f) || !formations.IsActive(f))
            {
                return false;
            }

            NavLayer land = world.Navigation[0];
            NavMetrics nm = land.Grid.Metrics;
            target = formations.PlaceOf(f, m.FormationPlace, world.Map.Metrics);
            if (land.Grid.IsUsable(nm.NodeOf(target)))
            {
                return true;
            }

            // Shrunk in a narrow pass: the place falls on blocked ground, so the member walks to the point itself.
            target = formations.Position(f);
            return land.Grid.IsUsable(nm.NodeOf(target));
        }

        /// <summary>True when the waypoint lies behind the formation point (members beside the route skip past it).</summary>
        internal static bool IsBehindFormation(World world, in MoverState m, WorldCoord waypoint)
        {
            if (m.Formation == 0 || !world.Formations.IsActive(m.Formation - 1))
            {
                return false;
            }

            int f = m.Formation - 1;
            WorldOffset d = world.Map.Metrics.Offset(world.Formations.Position(f), waypoint);
            Angle h = world.Formations.Heading(f);
            return (((long)h.Sin().Raw * d.RawX) + ((long)h.Cos().Raw * d.RawZ)) < 0;
        }

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            Formations formations = _world.Formations;
            for (int f = 0; f < formations.HighWater; f++)
            {
                if (!formations.IsAlive(f))
                {
                    continue;
                }

                EntityId first = formations.MemberAt(f, 0);
                if (!_world.Movers.TryGet(first, out IMoverPool firstPool, out int firstSlot))
                {
                    formations.Compact(f, _world);
                    first = formations.MemberAt(f, 0);
                    if (!_world.Movers.TryGet(first, out firstPool, out firstSlot))
                    {
                        EndAll(f);
                        continue;
                    }
                }

                MovementStats stats = firstPool.Stats(firstSlot);
                int ticks = stats.TicksPerTurn;
                bool turnTick = ((context.Tick + f) % ticks) == 0;
                if (!formations.IsActive(f))
                {
                    if (turnTick && context.Tick >= formations.FormAt(f))
                    {
                        TryActivate(f, firstPool, firstSlot);
                    }

                    continue;
                }

                if (turnTick)
                {
                    Turn(f, ticks);
                    if (!formations.IsAlive(f))
                    {
                        continue;
                    }
                }

                // Every tick: the point travels at the pace.
                int pace = formations.Pace(f);
                Angle heading = formations.Heading(f);
                WorldCoord at = formations.Position(f);
                WorldCoord next = _world.Map.Metrics.Wrap(at + WorldOffset.FromRaw(
                    (int)(((long)heading.Sin().Raw * pace) >> 16), (int)(((long)heading.Cos().Raw * pace) >> 16)));
                formations.Move(f, next, heading);
            }
        }

        private void TryActivate(int f, IMoverPool firstPool, int firstSlot)
        {
            Formations formations = _world.Formations;
            ref MoverState lead = ref firstPool.Mover(firstSlot);
            if (lead.Status == MoveStatus.WaitingForRoute)
            {
                return; // still waiting for its route: try again next turn
            }

            if (lead.Status != MoveStatus.Following || lead.Formation != f + 1)
            {
                EndAll(f); // it arrived (a short walk) or was given another order: no group
                return;
            }

            WorldCoord at = firstPool.Transform(firstSlot).Position;
            if (_world.Map.Metrics.IsWithinUnits(at, formations.Goal(f), FormationRules.NearGoalUnits))
            {
                EndAll(f);
                return;
            }

            DropInvalid(f);
            formations.Compact(f, _world);
            if (formations.CountOf(f) < 2)
            {
                EndAll(f);
                return;
            }

            formations.Activate(f, at, lead.MoveHeading, lead.Route, lead.Waypoint, LayoutDelay());

            // A member that joins walks to its place at half the pace (the next turn sets the formation speeds).
            for (int place = 1; place < Formations.MaxPlaces; place++)
            {
                if (_world.Movers.TryGet(formations.MemberAt(f, place), out IMoverPool pool, out int slot))
                {
                    ref MoverState m = ref pool.Mover(slot);
                    m.CruiseSpeed = formations.Pace(f) / 2;
                    m.Speed = m.CruiseSpeed;
                }
            }
        }

        private void Turn(int f, int ticks)
        {
            Formations formations = _world.Formations;
            MapMetrics map = _world.Map.Metrics;
            DropInvalid(f);

            // Leave rules, per member.
            for (int place = 0; place < Formations.MaxPlaces; place++)
            {
                EntityId id = formations.MemberAt(f, place);
                if (!_world.Movers.TryGet(id, out IMoverPool pool, out int slot))
                {
                    continue;
                }

                ref MoverState m = ref pool.Mover(slot);
                WorldCoord at = pool.Transform(slot).Position;
                bool leave = map.DistanceSquaredRaw(at, formations.PlaceOf(f, place, map)) > Square(2048);
                if (!leave && TryOwnWaypoint(in m, out WorldCoord own) && !map.IsWithinUnits(at, own, FormationRules.LeaveDistance))
                {
                    int off = Math.Abs(formations.Heading(f).DeltaTo(Angle.Atan2(map.Offset(at, own))));
                    leave = off >= FormationRules.LeaveAngle;
                }

                if (leave)
                {
                    LeaveAndWalkOn(id, pool, slot, ref m);
                }
            }

            formations.Compact(f, _world);
            if (formations.CountOf(f) < 2 || map.IsWithinUnits(formations.Position(f), formations.Goal(f), FormationRules.NearGoalUnits))
            {
                EndAll(f);
                return;
            }

            // The point heads for the first member's next waypoint.
            EntityId first = formations.MemberAt(f, 0);
            _world.Movers.TryGet(first, out IMoverPool firstPool, out int firstSlot);
            ref MoverState lead = ref firstPool.Mover(firstSlot);
            if (!lead.Route.Equals(formations.Route(f)))
            {
                formations.SetRoute(f, lead.Route, lead.Waypoint);
            }

            WorldCoord point = formations.Position(f);
            WorldCoord target = lead.Goal;
            RouteRef route = formations.Route(f);
            if (!route.IsNone && !route.IsDirect && _world.Navigation[route.Layer].Store.IsLive(route.Path))
            {
                PathStore store = _world.Navigation[route.Layer].Store;
                int count = store.WaypointCount(route.Path);
                int waypoint = Math.Min(formations.Waypoint(f), count - 1);
                while (waypoint < count - 1 && map.IsWithinUnits(point, store.Waypoint(route.Path, waypoint), LookAheadUnits))
                {
                    waypoint++;
                }

                formations.SetRoute(f, route, waypoint);
                target = store.Waypoint(route.Path, waypoint);
            }

            WorldOffset toTarget = map.Offset(point, target);
            Angle heading = toTarget.RawX != 0 || toTarget.RawZ != 0 ? Angle.Atan2(toTarget) : formations.Heading(f);
            formations.Move(f, point, heading);

            // Layout: rows, now and then the wedge.
            int turns = formations.LayoutTurns(f) - 1;
            if (turns > 0)
            {
                formations.SetLayout(f, formations.IsWedge(f), turns);
            }
            else if (formations.IsWedge(f))
            {
                formations.SetLayout(f, false, LayoutDelay());
            }
            else if (_world.Rng.NextInt(FormationRules.WedgeChanceOneIn) == 0)
            {
                formations.SetLayout(f, true, FormationRules.WedgeTurns);
            }
            else
            {
                formations.SetLayout(f, false, LayoutDelay());
            }

            // Speeds: in place → the pace while the first member is in place, else wait; out of place → catch up.
            bool firstInPlace = InPlace(f, 0, firstPool, firstSlot, out _);
            for (int place = 0; place < Formations.MaxPlaces; place++)
            {
                if (!_world.Movers.TryGet(formations.MemberAt(f, place), out IMoverPool pool, out int slot))
                {
                    continue;
                }

                MovementStats stats = pool.Stats(slot);
                ref MoverState m = ref pool.Mover(slot);
                int speed = InPlace(f, place, pool, slot, out _)
                    ? (firstInPlace ? formations.Pace(f) : 0)
                    : (int)((long)stats.BaseSpeed * stats.Profile.CatchUpPercent / 100);
                m.CruiseSpeed = speed;
                m.Speed = speed;
            }
        }

        private bool InPlace(int f, int place, IMoverPool pool, int slot, out WorldCoord target)
        {
            MovementStats stats = pool.Stats(slot);
            target = _world.Formations.PlaceOf(f, place, _world.Map.Metrics);
            WorldOffset d = _world.Map.Metrics.Offset(pool.Transform(slot).Position, target);
            long slack = (long)stats.Profile.GroupPlaceSlack << WorldCoord.SubUnitBits;
            return Math.Abs((long)d.RawX) <= slack && Math.Abs((long)d.RawZ) <= slack;
        }

        // The member's own next waypoint on its route.
        private bool TryOwnWaypoint(in MoverState m, out WorldCoord waypoint)
        {
            waypoint = default;
            if (m.Route.IsNone || m.Route.IsDirect)
            {
                return false;
            }

            PathStore store = _world.Navigation[m.Route.Layer].Store;
            if (!store.IsLive(m.Route.Path))
            {
                return false;
            }

            int count = store.WaypointCount(m.Route.Path);
            waypoint = store.Waypoint(m.Route.Path, Math.Min(m.Waypoint, count - 1));
            return true;
        }

        // Members that died, were given another order or stopped walking are no longer in the group.
        private void DropInvalid(int f)
        {
            Formations formations = _world.Formations;
            for (int place = 0; place < Formations.MaxPlaces; place++)
            {
                EntityId id = formations.MemberAt(f, place);
                if (id.IsNone)
                {
                    continue;
                }

                if (!_world.Movers.TryGet(id, out IMoverPool pool, out int slot))
                {
                    var none = default(MoverState);
                    none.Formation = (ushort)(f + 1);
                    none.FormationPlace = (byte)place;
                    formations.Leave(id, ref none);
                    continue;
                }

                ref MoverState m = ref pool.Mover(slot);
                if (m.Formation != f + 1 || m.FormationPlace != place)
                {
                    var stale = default(MoverState);
                    stale.Formation = (ushort)(f + 1);
                    stale.FormationPlace = (byte)place;
                    formations.Leave(id, ref stale);
                    continue;
                }

                if (m.Status != MoveStatus.Following && m.Status != MoveStatus.WaitingForRoute)
                {
                    formations.Leave(id, ref m);
                }
            }
        }

        private void LeaveAndWalkOn(EntityId id, IMoverPool pool, int slot, ref MoverState m)
        {
            _world.Formations.Leave(id, ref m);
            MovementOrders.RollSpeed(_world, ref m, pool.Stats(slot));
            WalkOnFromHere(id, pool, slot, ref m);
        }

        private void EndAll(int f)
        {
            Formations formations = _world.Formations;
            for (int place = 0; place < Formations.MaxPlaces; place++)
            {
                EntityId id = formations.MemberAt(f, place);
                if (_world.Movers.TryGet(id, out IMoverPool pool, out int slot))
                {
                    ref MoverState m = ref pool.Mover(slot);
                    if (m.Formation == f + 1)
                    {
                        // Out of the group everyone walks on at the group's pace, so they still arrive together.
                        formations.Leave(id, ref m);
                        if (m.IsMoving)
                        {
                            m.CruiseSpeed = formations.Pace(f) > 0 ? formations.Pace(f) : pool.Stats(slot).BaseSpeed;
                            m.Speed = m.CruiseSpeed;
                            WalkOnFromHere(id, pool, slot, ref m);
                        }
                    }
                }
            }

            formations.End(f);
        }

        // A member's own route was planned from where it started; walking on its place it may be far from it now (a side
        // place, a detour round a blocked place), and its next waypoint can lie behind or across an obstacle. Out of the
        // group it plans again from where it stands, as the original's leaver heads for its own next point.
        private void WalkOnFromHere(EntityId id, IMoverPool pool, int slot, ref MoverState m)
        {
            if (m.Status == MoveStatus.Following && !m.Route.IsDirect)
            {
                MovementOrders.Request(_world, id, ref m, pool.Stats(slot), pool.Owner(slot), PathRequestKind.Replan);
            }
        }

        private int LayoutDelay() => FormationRules.LayoutCheckTurns + _world.Rng.NextInt(FormationRules.LayoutCheckJitter);

        private static long Square(int units)
        {
            long raw = (long)units << WorldCoord.SubUnitBits;
            return raw * raw;
        }
    }
}
