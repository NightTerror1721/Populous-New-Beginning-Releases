using System;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// What a unit is doing, as an open set of kinds (plan F8, D2): one handler per kind in the <see cref="ActivityRegistry"/>.
    /// 0 = none (the selector picks one on the unit's next turn). The numbers are stable: they are hashed and replayed.
    /// </summary>
    public readonly struct ActivityKind : IEquatable<ActivityKind>
    {
        /// <summary>The kind's number.</summary>
        public readonly ushort Value;

        /// <summary>The kind numbered <paramref name="value"/>.</summary>
        public ActivityKind(ushort value)
        {
            Value = value;
        }

        /// <summary>True for <see cref="ActivityKinds.None"/>.</summary>
        public bool IsNone => Value == 0;

        /// <inheritdoc />
        public bool Equals(ActivityKind other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is ActivityKind other && Value == other.Value;

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <summary>Same kind.</summary>
        public static bool operator ==(ActivityKind a, ActivityKind b) => a.Value == b.Value;

        /// <summary>Different kinds.</summary>
        public static bool operator !=(ActivityKind a, ActivityKind b) => a.Value != b.Value;

        /// <inheritdoc />
        public override string ToString() => ActivityKinds.NameOf(this);
    }
}
