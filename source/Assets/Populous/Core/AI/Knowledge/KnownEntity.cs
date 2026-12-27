using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Knowledge
{
    /// <summary>An enemy person, building or vehicle as a tribe last saw it under fog (plan F15.3, step 4).</summary>
    public readonly struct KnownEntity
    {
        /// <summary>A sighting.</summary>
        public KnownEntity(EntityId id, TribeId owner, int definition, WorldCoord position, long seenTick)
        {
            Id = id;
            Owner = owner;
            Definition = definition;
            Position = position;
            SeenTick = seenTick;
        }

        /// <summary>The entity (its kind says person, building or vehicle).</summary>
        public EntityId Id { get; }

        /// <summary>Its tribe.</summary>
        public TribeId Owner { get; }

        /// <summary>Its definition index (units, buildings or vehicles by <see cref="Id"/>'s kind).</summary>
        public int Definition { get; }

        /// <summary>Where it was.</summary>
        public WorldCoord Position { get; }

        /// <summary>When it was last seen.</summary>
        public long SeenTick { get; }
    }
}
