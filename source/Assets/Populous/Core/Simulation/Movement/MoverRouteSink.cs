using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Events;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The movers' answer box for <see cref="PathService"/> (plan F7.6–F7.7): a route goes to the mover that asked if it
    /// still moves (else it is released at once); a partial route makes the closest reachable point its goal and
    /// remembers the regions version for the retry (D13, D17); a failure with no route to keep fails the mover (301).
    /// </summary>
    public sealed class MoverRouteSink : IRouteSink
    {
        private readonly World _world;
        private ISimEventWriter _events;
        private long _tick;

        /// <summary>A sink for the movers of <paramref name="world"/>.</summary>
        public MoverRouteSink(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public void Begin(long tick, ISimEventWriter events)
        {
            _tick = tick;
            _events = events;
        }

        /// <inheritdoc />
        public bool IsAlive(EntityId mover)
        {
            if (!_world.Movers.TryGet(mover, out IMoverPool pool, out int slot))
            {
                return false;
            }

            return pool.Mover(slot).IsMoving;
        }

        /// <inheritdoc />
        public int CurrentNode(EntityId mover, int layer)
        {
            _world.Movers.TryGet(mover, out IMoverPool pool, out int slot);
            WorldCoord at = pool.Transform(slot).Position;
            if (pool.Kind == EntityKind.Unit && pool.Stats(slot).Domain == MovementDomain.Land)
            {
                // A person on a coast cell plans from one cell inland.
                at = ShoreLand.ShiftInland(_world.Map, at);
            }

            return _world.Navigation.Metrics.NodeOf(at);
        }

        /// <inheritdoc />
        public void OnRouteReady(EntityId mover, RouteRef route, PlanStatus status)
        {
            if (!_world.Movers.TryGet(mover, out IMoverPool pool, out int slot) || !pool.Mover(slot).IsMoving)
            {
                _world.Navigation[route.Layer].Store.Release(route.Path);
                return;
            }

            ref MoverState m = ref pool.Mover(slot);
            if (!m.Route.IsNone && !m.Route.IsDirect)
            {
                _world.Navigation[m.Route.Layer].Store.Release(m.Route.Path);
            }

            m.Route = route;
            m.Waypoint = 0;
            m.RefineAsked = false;
            m.StuckTicks = 0;
            m.Status = MoveStatus.Following;
            NavLayer layer = _world.Navigation[route.Layer];
            if (status == PlanStatus.Partial && !layer.Store.HasUnrefinedLegs(route.Path))
            {
                int count = layer.Store.WaypointCount(route.Path);
                m.Goal = layer.Store.Waypoint(route.Path, count - 1);
                m.GoalUnreached = true;
                m.RegionsVersion = layer.Regions.Version;
            }
        }

        /// <inheritdoc />
        public void OnRouteFailed(EntityId mover, PlanStatus status)
        {
            if (!_world.Movers.TryGet(mover, out IMoverPool pool, out int slot))
            {
                return;
            }

            ref MoverState m = ref pool.Mover(slot);
            if (!m.Route.IsNone)
            {
                // A replan or refinement failed: keep following the route it has.
                return;
            }

            m.Status = MoveStatus.Failed;
            m.Speed = 0;
            pool.SetMoving(slot, false, _tick);
            _events?.Emit(MovementEvents.Failed(_tick, mover, (int)status));
        }
    }
}
