using Populous.Core.Identity;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// The movers' side of <see cref="PathService"/>: says whether a requester still exists and where it is now, and
    /// receives the answers. Movement (F7.7) implements it; tests use a fake.
    /// </summary>
    public interface IRouteSink
    {
        /// <summary>Called once per tick before the answers of that tick.</summary>
        void Begin(long tick, Populous.Simulation.Events.ISimEventWriter events);

        /// <summary>True while <paramref name="mover"/> exists and still wants its route.</summary>
        bool IsAlive(EntityId mover);

        /// <summary>The node of <paramref name="mover"/> on layer <paramref name="layer"/> now (replanning starts from it).</summary>
        int CurrentNode(EntityId mover, int layer);

        /// <summary>A route for <paramref name="mover"/>, already retained for it; <paramref name="status"/> is Partial when it ends at the closest reachable node.</summary>
        void OnRouteReady(EntityId mover, RouteRef route, PlanStatus status);

        /// <summary>No route for <paramref name="mover"/>.</summary>
        void OnRouteFailed(EntityId mover, PlanStatus status);
    }
}
