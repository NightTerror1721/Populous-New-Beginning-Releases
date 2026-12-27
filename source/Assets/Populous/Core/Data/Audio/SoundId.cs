using System;

namespace Populous.Data.Audio
{
    /// <summary>A sound interned by <see cref="SoundCatalog"/>: its index there, so the players compare ints, not names.</summary>
    public readonly struct SoundId : IEquatable<SoundId>
    {
        /// <summary>No sound.</summary>
        public static readonly SoundId None = new SoundId(-1);

        /// <summary>The sound at <paramref name="value"/> in its catalogue.</summary>
        public SoundId(int value) => Value = value;

        /// <summary>Index in the catalogue; −1 = none.</summary>
        public int Value { get; }

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Value < 0;

        /// <inheritdoc />
        public bool Equals(SoundId other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is SoundId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <inheritdoc />
        public override string ToString() => IsNone ? "none" : "sound#" + Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(SoundId a, SoundId b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(SoundId a, SoundId b) => a.Value != b.Value;
    }
}
