using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>Releases the path and drops the pending request of a mover that is being destroyed.</summary>
    internal sealed class MoverReleaser : IMoverReleaseListener
    {
        private readonly World _world;

        public MoverReleaser(World world)
        {
            _world = world;
        }

        public void OnMoverReleasing(EntityId id, ref MoverState movement)
        {
            MovementOrders.ReleaseRoute(_world, id, ref movement);
            Arrival.ReleaseSlot(_world, id, ref movement, _world.Tick);
            _world.Formations.Leave(id, ref movement);
        }
    }
}