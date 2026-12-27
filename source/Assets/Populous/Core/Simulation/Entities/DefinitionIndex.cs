using System;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Position of a definition in its <see cref="Populous.Data.Definitions.GameDefinitions"/> list (units, buildings or
    /// scenery, by context): two bytes in every entity struct instead of a string id (plan F5, D9). Resolved once, at
    /// match creation, by <see cref="Definitions.MatchDefinitions"/>.
    /// </summary>
    public readonly struct DefinitionIndex : IEquatable<DefinitionIndex>
    {
        /// <summary>Largest index.</summary>
        public const int MaxValue = ushort.MaxValue;

        /// <summary>The index.</summary>
        public readonly ushort Value;

        private DefinitionIndex(ushort value)
        {
            Value = value;
        }

        /// <summary>The index <paramref name="value"/> (0 … 65,535).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside 0 … 65,535.</exception>
        public static DefinitionIndex FromInt(int value)
        {
            if ((uint)value > MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "A definition index is 0…65,535.");
            }
            return new DefinitionIndex((ushort)value);
        }

        /// <summary>Same index.</summary>
        public static bool operator ==(DefinitionIndex a, DefinitionIndex b) => a.Value == b.Value;

        /// <summary>Different index.</summary>
        public static bool operator !=(DefinitionIndex a, DefinitionIndex b) => a.Value != b.Value;

        /// <inheritdoc />
        public bool Equals(DefinitionIndex other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is DefinitionIndex other && Value == other.Value;

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <summary>"#3" (allocates).</summary>
        public override string ToString() => "#" + Value;
    }
}
