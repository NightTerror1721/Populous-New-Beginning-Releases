using System;

namespace Populous.Simulation.Events
{
    /// <summary>Type id of a <see cref="SimEvent"/>. Engine kinds are the constants of <see cref="SimEventKinds"/>, in number ranges per phase.</summary>
    public readonly struct SimEventKind : IEquatable<SimEventKind>
    {
        /// <summary>A kind with the given number.</summary>
        public SimEventKind(ushort value)
        {
            Value = value;
        }

        /// <summary>The number (0 is no kind).</summary>
        public ushort Value { get; }

        /// <inheritdoc />
        public bool Equals(SimEventKind other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is SimEventKind other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(SimEventKind a, SimEventKind b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(SimEventKind a, SimEventKind b) => a.Value != b.Value;

        /// <summary>The kind's name (allocates for unknown kinds; debug only).</summary>
        public override string ToString() => SimEventKinds.NameOf(this);
    }
}
