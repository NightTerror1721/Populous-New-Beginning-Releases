using Populous.Simulation.Entities;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// One kind of activity (plan F8, D2): a stateless strategy shared by every unit; all its state lives in
    /// <see cref="UnitData.Activity"/>. Must not allocate.
    /// </summary>
    public interface IUnitActivityHandler
    {
        /// <summary>The kind it carries out.</summary>
        ActivityKind Kind { get; }

        /// <summary>The unit starts the activity (step 0, entry not run yet; <see cref="UnitActivity.Order"/> already set).</summary>
        void Enter(in ActivityContext context, ref UnitData unit);

        /// <summary>
        /// Once per unit turn. Return Done or Failed to end; an idle activity may instead hand over with
        /// <see cref="ActivityMachine.Change"/> (e.g. roam → eat) and return Continue.
        /// </summary>
        ActivityResult Turn(in ActivityContext context, ref UnitData unit);

        /// <summary>Releases what the activity claimed (movement, slots, shares).</summary>
        void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason);
    }
}
