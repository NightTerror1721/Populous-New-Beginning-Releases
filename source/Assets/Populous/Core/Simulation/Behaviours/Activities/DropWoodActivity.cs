using Populous.Simulation.Entities;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary><c>drop-wood</c> (plan F8, D18): the unit stops and drops its wood as piles where it stands, then the order is done.</summary>
    public sealed class DropWoodActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.DropWood;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            IdleMoves.Stand(in context);
            Wood.Drop(context.World, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit) => ActivityResult.Done;

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }
    }
}
