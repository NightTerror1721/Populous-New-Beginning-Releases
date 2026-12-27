using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.EntityDestroyed"/>: an entity was released at the end of a tick; its id is
    /// stale from now on. A = id (raw), B = kind.
    /// </summary>
    public static class EntityDestroyedEvent
    {
        /// <summary>The event for <paramref name="id"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, EntityId id) =>
            new SimEvent(tick, SimEventKinds.EntityDestroyed, (long)id.Raw, (long)id.Kind, 0, 0);

        /// <summary>The released entity (now stale).</summary>
        public static EntityId ReadId(in SimEvent simEvent)
        {
            EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id);
            return id;
        }

        /// <summary>Its kind.</summary>
        public static EntityKind ReadKind(in SimEvent simEvent) => (EntityKind)simEvent.B;
    }
}
