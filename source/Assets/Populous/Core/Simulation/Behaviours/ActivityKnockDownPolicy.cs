using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// The behaviours' answer to <see cref="IKnockDownPolicy"/> (finding E): a person fleeing (state 26) or held by a hunter
    /// (state 40) keeps its activity when it stands again.
    /// </summary>
    public sealed class ActivityKnockDownPolicy : IKnockDownPolicy
    {
        private readonly EntityPool<UnitData> _units;

        /// <summary>The policy for the units of <paramref name="units"/>.</summary>
        public ActivityKnockDownPolicy(EntityPool<UnitData> units)
        {
            _units = units ?? throw new ArgumentNullException(nameof(units));
        }

        /// <inheritdoc />
        public bool KeepsActivity(EntityId unit)
        {
            if (!_units.IsAlive(unit))
            {
                return false;
            }

            ActivityKind kind = _units.Get(unit).Activity.Kind;
            return kind == ActivityKinds.Flee || kind == ActivityKinds.Held || kind == ActivityKinds.Fight; // a fighter knocked back stays in its fight
        }
    }
}
