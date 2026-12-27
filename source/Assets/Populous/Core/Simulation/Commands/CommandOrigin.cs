using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands
{
    /// <summary>Who issued a command: the tribe it acts for (Neutral = none) and the kind of source. Part of the order key (plan F4, D7).</summary>
    public readonly struct CommandOrigin : IEquatable<CommandOrigin>
    {
        /// <summary>An origin.</summary>
        public CommandOrigin(TribeId tribe, CommandSource source)
        {
            Tribe = tribe;
            Source = source;
        }

        /// <summary>The engine: neutral tribe, <see cref="CommandSource.System"/>.</summary>
        public static CommandOrigin System => default;

        /// <summary>The tribe the command acts for.</summary>
        public TribeId Tribe { get; }

        /// <summary>The kind of source.</summary>
        public CommandSource Source { get; }

        /// <inheritdoc />
        public bool Equals(CommandOrigin other) => Tribe == other.Tribe && Source == other.Source;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CommandOrigin other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (Tribe.Raw << 8) | (int)Source;

        /// <summary>Equality.</summary>
        public static bool operator ==(CommandOrigin a, CommandOrigin b) => a.Equals(b);

        /// <summary>Inequality.</summary>
        public static bool operator !=(CommandOrigin a, CommandOrigin b) => !a.Equals(b);

        /// <summary>"Tribe 1/Human" (allocates; debug only).</summary>
        public override string ToString() => Tribe + "/" + Source;
    }
}
