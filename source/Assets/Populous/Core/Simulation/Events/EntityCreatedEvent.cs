using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.EntityCreated"/>: an entity was created during a tick (not the level's
    /// starting entities, which exist before tick 0). A = id (raw), B = kind, C = definition index, D = owner (raw).
    /// </summary>
    public static class EntityCreatedEvent
    {
        /// <summary>The event for <paramref name="id"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, EntityId id, DefinitionIndex definition, TribeId owner) =>
            new SimEvent(tick, SimEventKinds.EntityCreated, (long)id.Raw, (long)id.Kind, definition.Value, owner.Raw);

        /// <summary>The new entity.</summary>
        public static EntityId ReadId(in SimEvent simEvent)
        {
            EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id);
            return id;
        }

        /// <summary>Its kind.</summary>
        public static EntityKind ReadKind(in SimEvent simEvent) => (EntityKind)simEvent.B;

        /// <summary>Its definition, in the table of its kind.</summary>
        public static DefinitionIndex ReadDefinition(in SimEvent simEvent) => DefinitionIndex.FromInt((int)simEvent.C);

        /// <summary>Its owner.</summary>
        public static TribeId ReadOwner(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.D);
    }
}
