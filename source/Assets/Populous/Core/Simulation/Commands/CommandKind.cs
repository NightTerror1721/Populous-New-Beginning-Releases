using System;

namespace Populous.Simulation.Commands
{
    /// <summary>Registered command type id: dense, per match, given by the <see cref="CommandRegistry"/> (replays store names, not ids).</summary>
    public readonly struct CommandKind : IEquatable<CommandKind>
    {
        internal CommandKind(ushort value)
        {
            Value = value;
        }

        /// <summary>The id; 0 is no kind, registered kinds start at 1.</summary>
        public ushort Value { get; }

        /// <summary>False for <c>default</c>.</summary>
        public bool IsValid => Value != 0;

        /// <inheritdoc />
        public bool Equals(CommandKind other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CommandKind other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(CommandKind a, CommandKind b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(CommandKind a, CommandKind b) => a.Value != b.Value;
    }
}
