using System;

namespace Populous.Data.Levels
{
    /// <summary>A reference to one element of a level (a placement, a discovery or a trigger) by list and index.</summary>
    public readonly struct LevelElementRef : IEquatable<LevelElementRef>
    {
        /// <summary>A reference.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative index.</exception>
        public LevelElementRef(LevelElementKind kind, int index)
        {
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "an element index is 0 or more");
            }

            Kind = kind;
            Index = index;
        }

        /// <summary>Which list.</summary>
        public LevelElementKind Kind { get; }

        /// <summary>Index in that list.</summary>
        public int Index { get; }

        /// <inheritdoc />
        public bool Equals(LevelElementRef other) => Kind == other.Kind && Index == other.Index;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is LevelElementRef other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => ((int)Kind << 24) ^ Index;

        /// <summary>"placement 3" (allocates).</summary>
        public override string ToString() => Kind.ToString().ToLowerInvariant() + " " + Index;
    }
}
