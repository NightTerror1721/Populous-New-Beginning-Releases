using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Inside a building (plan F9.9, D13; ActivityKind 16): the idle activity of an occupant. It does nothing (but a drum tower's
    /// shooter shoots from it: <see cref="Combat.TowerGuard"/>); it puts the unit out at the door when its building is gone or no
    /// longer finished, and when another activity replaces it (a new order), but a cast in range from inside (<see cref="CastActivity"/>).
    /// </summary>
    public sealed class InsideActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Inside;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            if (unit.Inside.IsNone)
            {
                return ActivityResult.Done;
            }

            EntityPool<BuildingData> buildings = context.World.Entities.Buildings;
            EntityId building = unit.Inside;
            if (buildings.IsAlive(building) && !buildings.IsDestroyRequested(building) && buildings.Get(building).Phase == BuildingPhase.Active)
            {
                Combat.TowerGuard.Turn(in context, ref unit, building); // a drum tower's shooter (F11.8)
                return ActivityResult.Continue;
            }

            HutOccupancy.Leave(context.World, context.Id, context.Tick, context.Events);
            return ActivityResult.Done;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            // A cast in range from inside is made there: she stays in her tower (CastActivity.CastsFromInside).
            if (reason != ActivityExit.Destroyed && !unit.Inside.IsNone && !CastActivity.CastsFromInside(context.World, context.Id, in unit))
            {
                HutOccupancy.Leave(context.World, context.Id, context.Tick, context.Events);
            }
        }
    }
}
