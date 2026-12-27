using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A count of one unit type in the Armageddon rules: the people a building turns into (<see cref="Building"/> set), or a
    /// range of the random-army option (<see cref="Building"/> null).
    /// </summary>
    public readonly struct ArmageddonPeople : IEquatable<ArmageddonPeople>
    {
        /// <summary>The count.</summary>
        /// <exception cref="ArgumentException">No unit or a negative count.</exception>
        public ArmageddonPeople(string building, string unit, int count)
        {
            if (string.IsNullOrEmpty(unit) || count < 0)
            {
                throw new ArgumentException("armageddon: a unit id and a count ≥ 0 expected");
            }

            Building = building;
            Unit = unit;
            Count = count;
        }

        /// <summary>The building id, or null in the random army.</summary>
        public string Building { get; }

        /// <summary>The unit id.</summary>
        public string Unit { get; }

        /// <summary>How many.</summary>
        public int Count { get; }

        /// <inheritdoc />
        public bool Equals(ArmageddonPeople other) => Building == other.Building && Unit == other.Unit && Count == other.Count;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is ArmageddonPeople other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => ((Building?.GetHashCode() ?? 0) * 31) ^ (Unit.GetHashCode() * 7) ^ Count;
    }
}
