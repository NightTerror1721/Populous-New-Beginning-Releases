using System;

namespace Populous.Data.Generation
{
    /// <summary>The world (look) of a generated map: Auto, Any (any world) or a fixed world id.</summary>
    public readonly struct WorldChoice : IEquatable<WorldChoice>
    {
        /// <summary>How it is chosen.</summary>
        public readonly WorldChoiceKind Kind;

        /// <summary>The world id when <see cref="Kind"/> is Fixed, otherwise null.</summary>
        public readonly string WorldId;

        private WorldChoice(WorldChoiceKind kind, string worldId)
        {
            Kind = kind;
            WorldId = worldId;
        }

        /// <summary>Seeded pick in the type's world group (the default).</summary>
        public static WorldChoice Auto => default;

        /// <summary>Seeded pick among every world.</summary>
        public static WorldChoice Any => new WorldChoice(WorldChoiceKind.Any, null);

        /// <summary>The world <paramref name="worldId"/>.</summary>
        public static WorldChoice Fixed(string worldId)
        {
            if (string.IsNullOrEmpty(worldId))
            {
                throw new ArgumentException("a fixed world needs an id", nameof(worldId));
            }

            return new WorldChoice(WorldChoiceKind.Fixed, worldId);
        }

        /// <inheritdoc/>
        public bool Equals(WorldChoice other) => Kind == other.Kind && string.Equals(WorldId, other.WorldId, StringComparison.Ordinal);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is WorldChoice other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            int length = WorldId?.Length ?? 0;
            return ((int)Kind * 397) ^ length;
        }

        /// <inheritdoc/>
        public override string ToString() => Kind == WorldChoiceKind.Fixed ? WorldId : Kind.ToString();
    }
}
