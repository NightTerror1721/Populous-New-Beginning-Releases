using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// A unit about to be released leaves its activity (<see cref="ActivityExit.Destroyed"/>), its order queue (each
    /// order loses one reference, plan F8.3) and its vehicle seat; a vehicle about to be released puts its riders off (plan
    /// F12.1.2); then the movement releaser drops its route and space.
    /// </summary>
    internal sealed class UnitBehaviourReleaser : IMoverReleaseListener
    {
        private readonly World _world;
        private readonly IMoverReleaseListener _movement;

        public UnitBehaviourReleaser(World world, IMoverReleaseListener movement)
        {
            _world = world;
            _movement = movement;
        }

        public void OnMoverReleasing(EntityId id, ref MoverState movement)
        {
            if (id.Kind == EntityKind.Unit)
            {
                ref UnitData unit = ref _world.Entities.Units.Get(id);
                ActivityContext c = ActivityContext.For(_world, id, _world.Tick, _world.Events);
                ActivityMachine.End(in c, ref unit, ActivityExit.Destroyed);
                _world.OrderQueues.Clear(id.Index);
                _world.Attackers.Forget(id.Index);
                _world.Crew.Drop(id, _world.Tick, _world.Events);
            }
            else if (id.Kind == EntityKind.Vehicle)
            {
                _world.Crew.OnVehicleReleasing(id.Index, _world.Tick, _world.Events);
            }

            _movement.OnMoverReleasing(id, ref movement);
        }
    }
}
