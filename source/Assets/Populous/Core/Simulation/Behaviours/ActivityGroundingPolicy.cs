using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// The behaviours' answer to <see cref="IGroundingPolicy"/>: a drowning person (state 2) sinks on its own
    /// (<see cref="Activities.DrowningActivity"/>); the changing land near it does not lift it back to the sea floor.
    /// </summary>
    public sealed class ActivityGroundingPolicy : IGroundingPolicy
    {
        /// <inheritdoc />
        public bool SinksOnItsOwn(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Drowning;
    }
}
