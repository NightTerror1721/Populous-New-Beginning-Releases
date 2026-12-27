using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Where a spell hurts its own caster's side (design catalogue <c>spells</c>, field <c>danger</c>): the AI keeps its own
    /// people and buildings out of <see cref="RadiusCells"/> of the cast point for <see cref="Turns"/> turns. All zero = safe.
    /// </summary>
    public readonly struct AiDangerZone : IEquatable<AiDangerZone>
    {
        /// <summary>A danger zone.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative radius or duration.</exception>
        public AiDangerZone(int radiusCells, int turns, bool hitsOwnUnits, bool hitsOwnBuildings)
        {
            if (radiusCells < 0 || turns < 0)
            {
                throw new ArgumentOutOfRangeException(radiusCells < 0 ? nameof(radiusCells) : nameof(turns), "must not be negative");
            }

            RadiusCells = radiusCells;
            Turns = turns;
            HitsOwnUnits = hitsOwnUnits;
            HitsOwnBuildings = hitsOwnBuildings;
        }

        /// <summary>Radius round the cast point, in cells (0 = only the target cell).</summary>
        public int RadiusCells { get; }

        /// <summary>How long the danger lasts, in turns (0 = only the cast turn).</summary>
        public int Turns { get; }

        /// <summary>Whether it hurts the caster's own people.</summary>
        public bool HitsOwnUnits { get; }

        /// <summary>Whether it hurts the caster's own buildings.</summary>
        public bool HitsOwnBuildings { get; }

        /// <summary>Whether it is harmless to its caster's side.</summary>
        public bool IsSafe => !HitsOwnUnits && !HitsOwnBuildings;

        /// <inheritdoc />
        public bool Equals(AiDangerZone other) =>
            RadiusCells == other.RadiusCells && Turns == other.Turns && HitsOwnUnits == other.HitsOwnUnits && HitsOwnBuildings == other.HitsOwnBuildings;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is AiDangerZone other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            int units = HitsOwnUnits ? 1 << 30 : 0;
            int buildings = HitsOwnBuildings ? 1 << 29 : 0;
            return (RadiusCells * 397) ^ Turns ^ units ^ buildings;
        }
    }
}
