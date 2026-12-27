using System;
using System.Runtime.InteropServices;
using Populous.Core.Threading;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// One locomotion for every domain (plan F7.8, F7.9), units then vehicles, slot order. Per moving mover and tick:
    /// the target (the waypoint ahead, switched within a look-ahead radius so corners are cut on curves; the goal on the
    /// last leg, on a direct route and while the route is still coming, so movers start at once); on the mover's turn
    /// tick, the original's per-turn rules (turn toward the target within the turn rate or the body-turn fractions,
    /// vehicles' speed rule) whose amounts are then spread over the turn's ticks (D34); the step, scaled by the slope on
    /// land (D24), clipped to the goal; the domain's move rules with a slide on the free axis; the height mode; then
    /// legs, refinements, stale paths, stuck movers and arrival. Idle movers that settled for the closest point retry
    /// when their layer's regions change (D17); a mover left where its domain cannot be gets <c>movement.medium-lost</c>;
    /// a standing mover whose ground changed is settled on it (<see cref="MoverGround"/>).
    /// With worker threads attached (<see cref="Matches.Match.AttachWorkers"/>, plan F18.1 P7) the turn steps are worked out on
    /// them and applied here in slot order, with the same result as on one thread.
    /// No allocation (but growing the plan arrays with the pools).
    /// </summary>
    public sealed class LocomotionSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "movers.locomotion";

        /// <summary>Distance (world units) at which a mover turns toward the next waypoint.</summary>
        public const int LookAheadUnits = 96;

        /// <summary>Ticks without progress before a mover asks for a new route.</summary>
        public const int StuckTicksLimit = 48;

        /// <summary>New routes a stuck mover may ask for before it gives up.</summary>
        public const int MaxRepaths = 3;

        /// <summary>
        /// Distance (world units, two navigation blocks) from the end of a route's refined part at which the mover asks for the
        /// next legs. Smoothing can leave only one or two waypoints on a long refined part, so the waypoint index alone would
        /// ask again as soon as each answer arrives.
        /// </summary>
        public const int RefineWithinUnits = 2 * NavMetrics.BlockSize * NavMetrics.UnitsPerNode;

        private const int RetryPeriodTicks = 16;

        /// <summary>
        /// Mover slots in use from which the turn steps go to the worker threads by default (plan F18.1 P7): below, sorting and
        /// planning on the workers costs more than it saves (measured, 4 threads: even at ~4,000 units).
        /// </summary>
        public const int DefaultParallelFromMovers = 4096;

        // Slots per chunk of the parallel plan (plan F18.1 P7): about a quarter of them step on a given tick.
        private const int PlanChunk = 512;

        private readonly World _world;
        private readonly TerrainSampler _ground;
        private readonly MoveRules _rules;
        private readonly PlanBody _planBody;
        private StepPlan[][] _plans = Array.Empty<StepPlan[]>();
        private long[][] _planned = Array.Empty<long[]>(); // per slot: the tick + 1 its plan is for (0: none)
        private int[][] _work = Array.Empty<int[]>(); // per chunk of slots, from its first slot on: the slots to update, in order
        private int[][] _workCount = Array.Empty<int[]>(); // per chunk: how many
        private StepPlan _noPlan;

        /// <summary>Locomotion for the movers of <paramref name="world"/>.</summary>
        public LocomotionSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _ground = new TerrainSampler(world.Map);
            _rules = new MoveRules(world.Navigation, _ground);
            _planBody = new PlanBody(this);
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            MoverPools pools = _world.Movers;
            Diagnostics.ISimProbe probe = _world.Probe;
            WorkerPool workers = _world.Workers;
            if (workers != null && workers.Threads > 1 && probe == null && MoverSlots(pools) >= _world.ParallelFromMovers)
            {
                TickPlanned(context, workers);
                return;
            }

            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPool pool = pools[p];
                int high = pool.HighWater;
                for (int slot = 0; slot < high; slot++)
                {
                    if (!pool.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    if (probe == null)
                    {
                        Update(pool, slot, context, null);
                    }
                    else
                    {
                        probe.Enter(Diagnostics.ProbeSections.Mover);
                        Update(pool, slot, context, probe);
                        probe.Exit(Diagnostics.ProbeSections.Mover);
                    }
                }
            }
        }

        // A straight walk through buildings limited to one building (MoverState.WallsOf) crosses only that building's cells.
        private bool CrossesAllowedWall(in MoverState m, WorldCoord next) =>
            m.WallsOf == 0 || (_world.Footprints.TryGetBuilding(_world.Map.Metrics.CellOf(next), out int slot) && slot == m.WallsOf - 1);

        private static int MoverSlots(MoverPools pools)
        {
            int slots = 0;
            for (int p = 0; p < pools.Count; p++)
            {
                slots += pools[p].HighWater;
            }

            return slots;
        }

        // One live mover's tick (the probe, when attached, times its branches).
        private void Update(IMoverPool pool, int slot, SimContext context, Diagnostics.ISimProbe probe)
        {
            ref MoverState m = ref pool.Mover(slot);
            bool offFeet = m.IsOffFeet;
            if (m.PushX != 0 || m.PushZ != 0 || m.PushY != 0 || m.Spin != 0 || offFeet)
            {
                probe?.Enter(Diagnostics.ProbeSections.Push);
                PushPhysics.Step(_world, _rules, _ground, pool, slot, ref m, context);
                probe?.Exit(Diagnostics.ProbeSections.Push);
                offFeet = m.IsOffFeet;
            }

            if (offFeet)
            {
                return; // knocked off its feet or carried
            }

            if (BodyMachine.TakeSettle(ref m) && !m.IsMoving)
            {
                probe?.Enter(Diagnostics.ProbeSections.Settle);
                MoverGround.Settle(in _ground, pool, slot, ref m, context.Tick); // a moving one: its step takes the ground's height
                probe?.Exit(Diagnostics.ProbeSections.Settle);
            }

            if (m.IsMoving)
            {
                // A walking mover steps once a turn, on its own turn tick, by the whole turn (the original's cadence; plan F18.1
                // P0.5): its turn rules and the turn's distance at once. The view slides it over the turn (MoveSpan).
                MovementStats walking = pool.Stats(slot);
                if (walking.TicksPerTurn > 1 && ((context.Tick + pool.TurnPhase(slot)) % walking.TicksPerTurn) != 0)
                {
                    return;
                }

                probe?.Enter(Diagnostics.ProbeSections.Step);
                Step(pool, slot, ref m, context, probe, ref _noPlan, false);
                probe?.Exit(Diagnostics.ProbeSections.Step);
            }
            else
            {
                if (m.FaceTicks > 0)
                {
                    probe?.Enter(Diagnostics.ProbeSections.Face);
                    Face(pool, slot, ref m, context.Tick);
                    probe?.Exit(Diagnostics.ProbeSections.Face);
                }

                if (((context.Tick + slot) % RetryPeriodTicks) == 0)
                {
                    probe?.Enter(Diagnostics.ProbeSections.IdleCheck);
                    CheckIdle(pool, slot, ref m, context);
                    probe?.Exit(Diagnostics.ProbeSections.IdleCheck);
                }
            }
        }

        // The turn step. Deferred (worked out off the simulation thread, plan F18.1 P7): it changes only m, a copy, and records its
        // side effects in the plan instead of making them; the rest of the world is only read.
        // CONTRACT of the deferred step (TickPlanned's exactness rests on it; LocomotionWorkersTests hold it): it may read only the
        // map and terrain, navigation grids and regions, its own route in the path store, formations, definitions, its own mover
        // (state, transform, stats, owner, turn phase) and PathService.IsPending of its own id. Never other movers' positions or
        // the spatial index, waiting spaces, the RNG, nor anything that computes and stores lazily on read (e.g.
        // NavClusters.IntraCost): those change during the serial updates or are not safe to read from several threads.
        private void Step(IMoverPool pool, int slot, ref MoverState m, SimContext context, Diagnostics.ISimProbe probe, ref StepPlan plan,
            bool deferred)
        {
            MovementStats stats = pool.Stats(slot);
            MovementProfile profile = stats.Profile;
            int ticks = Math.Max(1, stats.TicksPerTurn);
            ref EntityTransform transform = ref pool.Transform(slot);
            WorldCoord position = transform.Position;
            MapMetrics map = _world.Map.Metrics;
            EntityId id = pool.IdAt(slot);

            // 1. Target: the waypoint ahead, or the goal.
            probe?.Enter(Diagnostics.ProbeSections.StepTarget);
            bool finalLeg = true;
            WorldCoord target = m.Goal;
            if (m.Status == MoveStatus.Following && !m.Route.IsDirect && !m.Route.IsNone)
            {
                NavLayer layer = _world.Navigation[m.Route.Layer];
                PathStore store = layer.Store;
                if (!store.IsLive(m.Route.Path))
                {
                    m.Route = RouteRef.None;
                    m.Status = MoveStatus.WaitingForRoute;
                    Request(pool, slot, ref m, id, stats, PathRequestKind.Replan, ref plan, deferred);
                }
                else
                {
                    int count = store.WaypointCount(m.Route.Path);
                    bool unrefined = store.HasUnrefinedLegs(m.Route.Path);
                    long reach = (long)(id.Kind == EntityKind.Vehicle ? _world.Definitions.Source.VehicleRules.WaypointReach : LookAheadUnits)
                        << WorldCoord.SubUnitBits;
                    while (m.Waypoint < count - 1 && (map.DistanceSquaredRaw(position, store.Waypoint(m.Route.Path, m.Waypoint)) <= reach * reach
                        || FormationSystem.IsBehindFormation(_world, in m, store.Waypoint(m.Route.Path, m.Waypoint))))
                    {
                        m.Waypoint++;
                    }

                    if (m.Waypoint < count - 1 || unrefined)
                    {
                        target = store.Waypoint(m.Route.Path, Math.Min(m.Waypoint, count - 1));
                        finalLeg = false;
                        if (unrefined && m.Waypoint >= count - 1 && map.DistanceSquaredRaw(position, target) <= reach * reach)
                        {
                            target = m.Goal;
                        }
                    }

                    if (unrefined && !m.RefineAsked && m.Waypoint >= count - 2
                        && map.IsWithinUnits(position, store.Waypoint(m.Route.Path, count - 1), RefineWithinUnits))
                    {
                        m.RefineAsked = true;
                        Request(pool, slot, ref m, id, stats, PathRequestKind.Refine, ref plan, deferred);
                    }

                    // A request made in this step is pending from then on (PathService.Request).
                    if (store.IsStale(m.Route.Path) && !(deferred && plan.RequestCount > 0) && !_world.Paths.IsPending(id))
                    {
                        Request(pool, slot, ref m, id, stats, PathRequestKind.Replan, ref plan, deferred);
                    }
                }
            }

            probe?.Exit(Diagnostics.ProbeSections.StepTarget);

            // In a walking group the member walks to its place, not along its own route (F7.14).
            probe?.Enter(Diagnostics.ProbeSections.StepFormation);
            bool inFormation = FormationSystem.TryPlaceTarget(_world, in m, out WorldCoord place);
            if (inFormation)
            {
                target = place;
                finalLeg = false;
            }

            probe?.Exit(Diagnostics.ProbeSections.StepFormation);

            ArrivalRules arrivalRules = _world.Entities.Definitions.Source.Arrival;
            bool early = m.Status != MoveStatus.ToSlot && (
                ((stats.Arrival == ArrivalRule.StopAtGoal || stats.Arrival == ArrivalRule.Moor || stats.Domain != MovementDomain.Land)
                    && !m.Approach && map.IsWithinUnits(position, m.Goal, arrivalRules.StopAtGoalUnits) && (m.Speed <= stats.StopSpeed || !profile.Accelerates))
                || (m.Gliding && m.Speed <= stats.StopSpeed));
            if (early)
            {
                if (deferred)
                {
                    plan.End = StepEnd.Arrives;
                    return;
                }

                probe?.Enter(Diagnostics.ProbeSections.StepArrive);
                Arrive(pool, slot, ref m, id, context);
                probe?.Exit(Diagnostics.ProbeSections.StepArrive);
                return;
            }

            if (m.BounceTicks > 0)
            {
                // Flyer bounce (D31): straight on, away from the other flyer (counted in ticks, a turn at a time).
                m.BounceTicks = (byte)Math.Max(0, m.BounceTicks - ticks);
                target = map.Wrap(position + WorldOffset.FromRaw(m.MoveHeading.Sin().Raw, m.MoveHeading.Cos().Raw));
                finalLeg = false;
            }

            WorldOffset toTarget = map.Offset(position, target);
            long distance = (long)IntMath.Sqrt((ulong)(((long)toTarget.RawX * toTarget.RawX) + ((long)toTarget.RawZ * toTarget.RawZ)));

            // A vehicle (it accelerates) within its driver's arrival box of the end brakes from there on, still steering: it
            // drifts and turns to a stop, no braking ahead of the goal. A boat making for the shore (Approach) too: steering at
            // the exact shore point instead, it circled it for ever (its turn radius is wider than the step that would land it
            // there); once stopped it slides onto that point (BeginSettle).
            bool glides = id.Kind == EntityKind.Vehicle && profile.Accelerates;
            if (glides && finalLeg && !m.Gliding && map.IsWithinUnits(position, m.Goal, _world.Definitions.Source.VehicleRules.WaypointReach))
            {
                m.Gliding = true;
            }

            // 2–4. Per-turn rules (every step is on the mover's turn tick).
            bool holding = false; // a balloon waiting in place while it climbs over a model ahead: not stuck
            {
                Angle desired = distance > 0 ? Angle.Atan2(toTarget) : m.MoveHeading;
                int diff = m.MoveHeading.DeltaTo(desired);
                int turn = Steering.TurnMove(diff, profile);
                m.MoveTurn = (short)turn;
                // A leading body (boat) turns toward the goal direction itself, ahead of the move direction.
                Angle bodyGoal = profile.Body != null && profile.Body.Leads ? desired : m.MoveHeading + turn;
                m.BodyTurn = (short)Steering.TurnBody(m.BodyHeading.DeltaTo(bodyGoal), profile);
                if (profile.Accelerates)
                {
                    m.Speed = NextSpeed(m.Speed, m.Gliding ? 0 : m.CruiseSpeed, Math.Abs(diff - turn), finalLeg && !glides ? distance : long.MaxValue, stats);
                }
                else
                {
                    m.Speed = m.CruiseSpeed;
                }

                if (profile.Height == HeightMode.Flight)
                {
                    int perTurn = (int)(((long)m.Speed * ticks) >> WorldCoord.SubUnitBits);
                    int cruise = HeightControl.FlightTarget(_ground, profile.Flight, position, m.MoveHeading, perTurn);
                    if (id.Kind == EntityKind.Vehicle)
                    {
                        cruise = Math.Max(cruise, FlightClearance.Target(_world, profile.Flight, position, m.MoveHeading, perTurn));
                        if (FlightClearance.MustHold(_world, position, m.MoveHeading, perTurn, transform.Altitude))
                        {
                            m.Speed = 0;
                            holding = true;
                        }
                    }

                    m.Climb = (short)HeightControl.FlightClimb(profile.Flight, transform.Altitude, cruise);
                }
            }

            m.MoveHeading = m.MoveHeading + m.MoveTurn;
            if (profile.Body == null && distance > 0 && distance < (long)m.Speed * ticks * 4)
            {
                // Close to the target a turn-limited walker would circle it (turn radius ≈ 100 units): face it
                // (the original's arrive box of 56 units does the same job).
                m.MoveHeading = Angle.Atan2(toTarget);
                m.MoveTurn = 0;
            }
            m.BodyHeading = profile.Body == null ? m.MoveHeading : m.BodyHeading + m.BodyTurn;
            m.Roll = Steering.Lean(m.MoveHeading.DeltaTo(m.BodyHeading), m.Speed, m.Roll, profile);

            // 5. Step (the turn's: per-tick speed × ticks), slope, clip to the goal, move rules.
            probe?.Enter(Diagnostics.ProbeSections.StepSlope);
            int step = (profile.Slope != null ? SlopeSpeed.Step(_ground, profile.Slope, stats.SlopeMinStep, position, m.MoveHeading, m.Speed) : m.Speed)
                * ticks;
            probe?.Exit(Diagnostics.ProbeSections.StepSlope);
            if (m.BounceTicks > 0)
            {
                step = step * 24 / 32;
            }

            if (m.WaitTicks > 0 && stats.Domain == MovementDomain.Sea)
            {
                step = 0;
            }
            bool arrive = finalLeg && !glides && distance <= Math.Max(step, 1);
            WorldCoord next;
            if (arrive)
            {
                next = target;
            }
            else
            {
                next = map.Wrap(position + WorldOffset.FromRaw(
                    (int)(((long)m.MoveHeading.Sin().Raw * step) >> 16),
                    (int)(((long)m.MoveHeading.Cos().Raw * step) >> 16)));
            }

            probe?.Enter(Diagnostics.ProbeSections.StepMoveRules);
            bool approachLeg = m.Approach && map.IsWithinUnits(position, m.Goal, NavMetrics.UnitsPerNode * _world.Navigation.Rules.ApproachRadiusNodes);
            int layerIndex = stats.LayerIndex;
            // A straight walk into or out of a building (ThroughWalls) crosses building cells only: sea, cliffs and no-access
            // cells still stop it.
            MoveBlock block = _rules.Check(stats.Domain, layerIndex, approachLeg, position, next);
            bool creeping = false;
            if (block != MoveBlock.None && !(m.ThroughWalls && block == MoveBlock.Structure && CrossesAllowedWall(in m, next)))
            {
                // Slide along the free axis, else stay.
                var alongX = WorldCoord.FromRaw(next.RawX, position.RawZ);
                var alongZ = WorldCoord.FromRaw(position.RawX, next.RawZ);
                if (_rules.Check(stats.Domain, layerIndex, approachLeg, position, alongX) == MoveBlock.None)
                {
                    next = alongX;
                }
                else if (_rules.Check(stats.Domain, layerIndex, approachLeg, position, alongZ) == MoveBlock.None)
                {
                    next = alongZ;
                }
                else
                {
                    next = position;
                }

                arrive = false;
                if (next != position)
                {
                    // A slide of less than a quarter of the step (heading almost square to a steep band it cannot cross) counts
                    // as stuck: otherwise it creeps a few units a turn for ever and never asks again (navigation stalls C3).
                    WorldOffset slid = map.Offset(position, next);
                    creeping = ((long)Math.Max(Math.Abs(slid.RawX), Math.Abs(slid.RawZ)) * 4) < step;
                }
            }

            probe?.Exit(Diagnostics.ProbeSections.StepMoveRules);
            if ((next == position || creeping) && !arrive && !(inFormation && m.Speed == 0) && !holding)
            {
                m.StuckTicks = (byte)Math.Min(byte.MaxValue, m.StuckTicks + ticks);
                if (m.StuckTicks >= StuckTicksLimit)
                {
                    m.StuckTicks = 0;
                    if (m.Status == MoveStatus.ToSlot)
                    {
                        // Its waiting place in the cell cannot be reached in a straight line: it waits where it is.
                        if (deferred)
                        {
                            plan.End = StepEnd.Arrives;
                            return;
                        }

                        Arrive(pool, slot, ref m, id, context);
                        return;
                    }

                    if (stats.LayerIndex >= 0 && m.RepathCount < MaxRepaths)
                    {
                        m.RepathCount++;
                        Request(pool, slot, ref m, id, stats, PathRequestKind.Replan, ref plan, deferred);
                    }
                    else
                    {
                        if (deferred)
                        {
                            plan.End = StepEnd.Fails;
                            return;
                        }

                        Fail(pool, slot, ref m, id, context);
                        return;
                    }
                }
            }
            else
            {
                m.StuckTicks = 0;
            }

            // 7. Height.
            probe?.Enter(Diagnostics.ProbeSections.StepPlace);
            int altitude;
            switch (profile.Height)
            {
                case HeightMode.SeaSurface:
                    altitude = m.PushY != 0 ? transform.Altitude : 0; // thrown up by a push: PushPhysics flies it
                    break;
                case HeightMode.Flight:
                    altitude = Math.Max(_ground.HeightAt(next), transform.Altitude + m.Climb);
                    break;
                default:
                    // Falling (the ground fell away, MoverGround): it walks on and comes down by the push's gravity.
                    altitude = m.PushY < 0 ? Math.Max(_ground.HeightAt(next), transform.Altitude) : _ground.HeightAt(next);
                    break;
            }

            if (deferred)
            {
                plan.Moved = true;
                plan.Next = next;
                plan.NextAltitude = altitude;
                plan.Span = (byte)ticks;
                if (arrive)
                {
                    plan.End = StepEnd.Arrives;
                }

                return;
            }

            pool.Move(slot, next, altitude, m.BodyHeading, context.Tick);
            pool.Transform(slot).MoveSpan = (byte)ticks;
            probe?.Exit(Diagnostics.ProbeSections.StepPlace);

            // 8. Arrival (F7.11 adds waiting spaces and the vehicle settle).
            if (arrive)
            {
                probe?.Enter(Diagnostics.ProbeSections.StepArrive);
                Arrive(pool, slot, ref m, id, context);
                probe?.Exit(Diagnostics.ProbeSections.StepArrive);
            }
        }

        // A route request now, or recorded in the plan (as MovementOrders.Request: none for a mover without a layer).
        private void Request(IMoverPool pool, int slot, ref MoverState m, EntityId id, MovementStats stats, PathRequestKind kind,
            ref StepPlan plan, bool deferred)
        {
            if (!deferred)
            {
                MovementOrders.Request(_world, id, ref m, stats, pool.Owner(slot), kind);
            }
            else if (stats.LayerIndex >= 0)
            {
                plan.AddRequest(kind);
            }
        }

        // The tick with the turn steps worked out on the workers (plan F18.1 P7). First, in parallel, each live mover is sorted from
        // its state at the start of the system: nothing to do this tick (walking off its turn tick, or standing with nothing to turn
        // or retry), a plan (walking on its turn tick, on its feet, not pushed: the step worked out on a copy), or an update here
        // (everything else). Then, on this thread in slot order as always, the movers with a plan or an update: a plan applied when
        // the mover is still as the plan read it, otherwise the update made here. A mover's update changes only that mover, its
        // route requests, the spatial index, waiting spaces and events, and the step reads none of what another mover's update
        // changes, so the result is the serial one for any thread count; the hash tests hold it.
        private void TickPlanned(SimContext context, WorkerPool workers)
        {
            MoverPools pools = _world.Movers;
            if (_plans.Length < pools.Count)
            {
                Array.Resize(ref _plans, pools.Count);
                Array.Resize(ref _planned, pools.Count);
                Array.Resize(ref _work, pools.Count);
                Array.Resize(ref _workCount, pools.Count);
            }

            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPool pool = pools[p];
                int high = pool.HighWater;
                if (_plans[p] == null || _plans[p].Length < high)
                {
                    int length = Math.Max(high, (_plans[p]?.Length ?? 0) * 2);
                    _plans[p] = new StepPlan[length];
                    Array.Resize(ref _planned[p], length);
                    Array.Resize(ref _work[p], length);
                    Array.Resize(ref _workCount[p], ((length - 1) / PlanChunk) + 1);
                }

                _planBody.Begin(pool, _plans[p], _planned[p], _work[p], _workCount[p], context);
                workers.For(high, PlanChunk, _planBody);
            }

            _planBody.End();
            long stamp = context.Tick + 1;
            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPool pool = pools[p];
                StepPlan[] plans = _plans[p];
                long[] planned = _planned[p];
                int[] work = _work[p];
                int[] counts = _workCount[p];
                int chunks = pool.HighWater == 0 ? 0 : ((pool.HighWater - 1) / PlanChunk) + 1;
                for (int c = 0; c < chunks; c++)
                {
                    int first = c * PlanChunk;
                    int end = first + counts[c];
                    for (int i = first; i < end; i++)
                    {
                        int slot = work[i];
                        if (!pool.IsAliveSlot(slot))
                        {
                            continue;
                        }

                        if (planned[slot] == stamp)
                        {
                            if (TryApply(pool, slot, ref plans[slot], context))
                            {
                                continue;
                            }
                        }

                        Update(pool, slot, context, null);
                    }
                }
            }
        }

        // Sorts one slot (on a worker): false when its update does nothing this tick; a walking mover on its turn tick, on its feet
        // and not pushed, gets a plan.
        private bool Sort(IMoverPool pool, int slot, StepPlan[] plans, long[] planned, SimContext context)
        {
            if (!pool.IsAliveSlot(slot))
            {
                return false;
            }

            ref MoverState live = ref pool.Mover(slot);
            if (live.PushX != 0 || live.PushZ != 0 || live.PushY != 0 || live.Spin != 0 || live.IsOffFeet)
            {
                return true;
            }

            if (!live.IsMoving)
            {
                // As Update: settle, turn to face or retry the goal.
                return (live.BodyFlags & BodyFlags.Settle) != 0 || live.FaceTicks > 0 || ((context.Tick + slot) % RetryPeriodTicks) == 0;
            }

            MovementStats stats = pool.Stats(slot);
            if (stats.TicksPerTurn > 1 && ((context.Tick + pool.TurnPhase(slot)) % stats.TicksPerTurn) != 0)
            {
                return (live.BodyFlags & BodyFlags.Settle) != 0; // off its turn tick it only drops the settle signal
            }

            ref StepPlan plan = ref plans[slot];
            ref EntityTransform transform = ref pool.Transform(slot);
            plan.Before = live;
            plan.After = live;
            BodyMachine.TakeSettle(ref plan.After); // as Update: a moving mover's settle signal is dropped, its step takes the ground's height
            plan.Position = transform.Position;
            plan.Altitude = transform.Altitude;
            plan.RequestCount = 0;
            plan.Moved = false;
            plan.End = StepEnd.WalksOn;
            Step(pool, slot, ref plan.After, context, null, ref plan, true);
            plan.Id = pool.IdAt(slot);
            planned[slot] = context.Tick + 1;
            return true;
        }

        // Applies a plan made from the mover as it is now; false (nothing done) when the mover changed since.
        private bool TryApply(IMoverPool pool, int slot, ref StepPlan plan, SimContext context)
        {
            EntityId id = pool.IdAt(slot);
            if (id != plan.Id)
            {
                return false;
            }

            ref MoverState m = ref pool.Mover(slot);
            ref EntityTransform transform = ref pool.Transform(slot);
            if (transform.Position != plan.Position || transform.Altitude != plan.Altitude || !SameBytes(ref m, ref plan.Before))
            {
                return false;
            }

            m = plan.After;
            if (plan.RequestCount > 0)
            {
                MovementStats stats = pool.Stats(slot);
                for (int i = 0; i < plan.RequestCount; i++)
                {
                    MovementOrders.Request(_world, id, ref m, stats, pool.Owner(slot), plan.RequestAt(i));
                }
            }

            if (plan.End == StepEnd.Fails)
            {
                Fail(pool, slot, ref m, id, context);
                return true;
            }

            if (plan.Moved)
            {
                pool.Move(slot, plan.Next, plan.NextAltitude, m.BodyHeading, context.Tick);
                pool.Transform(slot).MoveSpan = plan.Span;
            }

            if (plan.End == StepEnd.Arrives)
            {
                Arrive(pool, slot, ref m, id, context);
            }

            return true;
        }

        private static bool SameBytes(ref MoverState a, ref MoverState b) =>
            MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref a, 1)).SequenceEqual(MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref b, 1)));

        // The original's vehicle speed rule, once per turn: quarter speed while turning more than the slowdown angle,
        // accelerate ×56/32 (from the minimum), brake ×22/32; brake near the goal, creeping at the stop speed.
        private static int NextSpeed(int speed, int cruise, int turnLeft, long distanceToGoal, MovementStats stats)
        {
            MovementProfile p = stats.Profile;
            int target = cruise;
            if (p.TurnSlowdownAngle > 0 && turnLeft > p.TurnSlowdownAngle)
            {
                target /= p.TurnSlowdownDivisor;
            }

            bool braking = distanceToGoal < (long)speed * stats.TicksPerTurn * 3;
            if (braking)
            {
                target = 0;
            }

            if (speed < target)
            {
                speed = Math.Min(target, Math.Max((int)((long)speed * p.AccelerateNumerator / 32), stats.MinMovingSpeed));
            }
            else if (speed > target)
            {
                speed = Math.Max(target, (int)((long)speed * p.BrakeNumerator / 32));
            }

            return braking && speed < stats.StopSpeed ? stats.StopSpeed : speed;
        }

        private void Arrive(IMoverPool pool, int slot, ref MoverState m, EntityId id, SimContext context)
        {
            MovementStats stats = pool.Stats(slot);
            m.ThroughWalls = false;
            m.WallsOf = 0;
            m.Gliding = false;
            if (m.ExitFirst)
            {
                // Out of the building at its door: now the route to the goal (plan F9.17).
                m.ExitFirst = false;
                MovementOrders.Start(_world, pool, slot, id, ref m, stats, m.RequestedGoal, context.Tick, false);
                return;
            }

            if (m.Status != MoveStatus.ToSlot && !m.Exact && (stats.Arrival == ArrivalRule.SharedCell || stats.Arrival == ArrivalRule.OwnCellCentre)
                && Arrival.TryToSlot(_world, pool, slot, ref m, stats, context.Tick))
            {
                return;
            }

            if (m.Status == MoveStatus.ToSlot && Arrival.FaceCentre(_world, ref m, pool.Transform(slot).Position))
            {
                // The drawn heading too: it kept the walking direction (outwards from the centre).
                ref EntityTransform placed = ref pool.Transform(slot);
                pool.Move(slot, placed.Position, placed.Altitude, m.BodyHeading, context.Tick);
            }

            if (pool.Kind == EntityKind.Vehicle)
            {
                Arrival.BeginSettle(_world, pool, slot, ref m, stats);
            }

            MovementOrders.ReleaseRoute(_world, id, ref m);
            m.Status = MoveStatus.Idle;
            m.Speed = 0;
            m.MoveTurn = 0;
            m.BodyTurn = 0;
            m.Climb = 0;
            pool.SetMoving(slot, false, context.Tick);
            context.Events.Emit(MovementEvents.Arrived(context.Tick, id, m.GoalUnreached));
        }

        private void Fail(IMoverPool pool, int slot, ref MoverState m, EntityId id, SimContext context)
        {
            MovementOrders.ReleaseRoute(_world, id, ref m);
            m.Status = MoveStatus.Failed;
            m.Speed = 0;
            pool.SetMoving(slot, false, context.Tick);
            context.Events.Emit(MovementEvents.Failed(context.Tick, id, 255));
        }

        // A standing mover turns its body toward the face heading at its turn rate, spread over the turn's ticks (plan F8, D6).
        private static void Face(IMoverPool pool, int slot, ref MoverState m, long tick)
        {
            MovementStats stats = pool.Stats(slot);
            int ticks = stats.TicksPerTurn;
            int k = (int)((tick + pool.TurnPhase(slot)) % ticks);
            Angle body = m.BodyHeading.RotateTowards(m.FaceHeading, Math.Max(1, TurnSpread.Share(stats.Profile.TurnRate, k, ticks)));
            if (body != m.BodyHeading)
            {
                m.BodyHeading = body;
                ref EntityTransform transform = ref pool.Transform(slot);
                pool.Move(slot, transform.Position, transform.Altitude, body, tick);
            }

            m.FaceTicks--;
        }

        // Idle movers: retry a goal that became reachable (D17, and people that could not walk to theirs); report a lost medium (D18).
        private void CheckIdle(IMoverPool pool, int slot, ref MoverState m, SimContext context)
        {
            MovementStats stats = pool.Stats(slot);
            if (stats.LayerIndex < 0)
            {
                return;
            }

            NavLayer layer = _world.Navigation[stats.LayerIndex];
            int node = _world.Navigation.Metrics.NodeOf(pool.Transform(slot).Position);
            // People on the land strip of a coast cell stand on land.
            bool medium = stats.Domain == MovementDomain.Sea ? layer.Grid.HasMedium(node)
                : (layer.Grid.FlagsOf(node) & NavNodeFlags.Land) != 0 || ShoreLand.IsLandAt(_world.Map, pool.Transform(slot).Position);
            if (!medium)
            {
                if (m.Status != MoveStatus.MediumLost)
                {
                    m.Status = MoveStatus.MediumLost;
                    context.Events.Emit(MovementEvents.MediumLost(context.Tick, pool.IdAt(slot)));
                }

                return;
            }

            if (m.Status == MoveStatus.MediumLost)
            {
                m.Status = MoveStatus.Idle;
            }

            if (m.Status == MoveStatus.Unreachable)
            {
                // Standing unable to reach its goal: the land changed (a bridge, a lowered hill), so it walks if it now can
                // (the original retries its route).
                if (m.RegionsVersion != layer.Regions.Version)
                {
                    m.RegionsVersion = layer.Regions.Version;
                    if (!MovementOrders.CannotWalkTo(_world, pool, slot, layer, m.Goal))
                    {
                        MovementOrders.Begin(_world, pool.IdAt(slot), m.RequestedGoal, context.Tick, m.Exact);
                    }
                }

                return;
            }

            if (m.GoalUnreached && m.RegionsVersion != layer.Regions.Version)
            {
                m.RegionsVersion = layer.Regions.Version;
                int goal = _world.Navigation.Metrics.NodeOf(m.RequestedGoal);
                if (layer.Regions.AreConnected(node, goal))
                {
                    MovementOrders.Start(_world, pool, slot, pool.IdAt(slot), ref m, stats, m.RequestedGoal, context.Tick, false);
                }
            }
        }

        // The parallel loop's body: sorts one pool's slots, chunk by chunk.
        private sealed class PlanBody : IParallelBody
        {
            private readonly LocomotionSystem _system;
            private IMoverPool _pool;
            private StepPlan[] _plans;
            private long[] _planned;
            private int[] _work;
            private int[] _workCount;
            private SimContext _context;

            public PlanBody(LocomotionSystem system) => _system = system;

            public void Begin(IMoverPool pool, StepPlan[] plans, long[] planned, int[] work, int[] workCount, SimContext context)
            {
                _pool = pool;
                _plans = plans;
                _planned = planned;
                _work = work;
                _workCount = workCount;
                _context = context;
            }

            public void End()
            {
                _pool = null;
                _plans = null;
                _planned = null;
                _work = null;
                _workCount = null;
                _context = null;
            }

            // [start, end) is one chunk (WorkerPool.For hands out whole chunks of PlanChunk).
            public void Run(int start, int end)
            {
                int count = 0;
                for (int slot = start; slot < end; slot++)
                {
                    if (_system.Sort(_pool, slot, _plans, _planned, _context))
                    {
                        _work[start + count] = slot;
                        count++;
                    }
                }

                _workCount[start / PlanChunk] = count;
            }
        }
    }
}
