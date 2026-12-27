using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.EntitySpawnRefused"/>: a creation was refused because the pool is at its
    /// ceiling. A = kind, B = definition index, C = owner (raw).
    /// </summary>
    public static class EntitySpawnRefusedEvent
    {
        /// <summary>The event for a refused creation.</summary>
        public static SimEvent Create(long tick, EntityKind kind, DefinitionIndex definition, TribeId owner) =>
            new SimEvent(tick, SimEventKinds.EntitySpawnRefused, (long)kind, definition.Value, owner.Raw, 0);

        /// <summary>The kind that was refused.</summary>
        public static EntityKind ReadKind(in SimEvent simEvent) => (EntityKind)simEvent.A;

        /// <summary>The definition asked for.</summary>
        public static DefinitionIndex ReadDefinition(in SimEvent simEvent) => DefinitionIndex.FromInt((int)simEvent.B);

        /// <summary>The owner asked for.</summary>
        public static TribeId ReadOwner(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.C);
    }
}
