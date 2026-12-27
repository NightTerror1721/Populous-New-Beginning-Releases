using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours
{
    /// <summary>The behaviours' answer to <see cref="IStopPolicy"/>: a guard come to its slot of a ring that may turn on keeps walking.</summary>
    public sealed class ActivityStopPolicy : IStopPolicy
    {
        /// <inheritdoc />
        public bool KeepsWalking(in UnitData unit) => GuardActivity.WalksOn(in unit);
    }
}
