using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.EntityPoolGrown"/>: a pool added a page during a tick (presentation grows
    /// its view pools to match). A = kind, B = new capacity (slots).
    /// </summary>
    public static class EntityPoolGrownEvent
    {
        /// <summary>The event for the pool of <paramref name="kind"/>, now holding <paramref name="capacity"/> slots.</summary>
        public static SimEvent Create(long tick, EntityKind kind, int capacity) =>
            new SimEvent(tick, SimEventKinds.EntityPoolGrown, (long)kind, capacity, 0, 0);

        /// <summary>The pool's kind.</summary>
        public static EntityKind ReadKind(in SimEvent simEvent) => (EntityKind)simEvent.A;

        /// <summary>Its new capacity.</summary>
        public static int ReadCapacity(in SimEvent simEvent) => (int)simEvent.B;
    }
}
