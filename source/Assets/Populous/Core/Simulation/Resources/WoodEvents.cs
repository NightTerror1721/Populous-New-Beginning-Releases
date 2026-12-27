using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Resources
{
    /// <summary>Typed views of the wood events 400–403 and 405 (plan F8, D22). A, B are raw ids; C an amount or a reason.</summary>
    public static class WoodEvents
    {
        /// <summary><c>wood.taken</c>: <paramref name="carrier"/> took <paramref name="units"/> from <paramref name="source"/>.</summary>
        public static SimEvent Taken(long tick, EntityId carrier, EntityId source, int units) =>
            new SimEvent(tick, SimEventKinds.WoodTaken, (long)carrier.Raw, (long)source.Raw, units, 0);

        /// <summary><c>wood.delivered</c>: <paramref name="carrier"/> gave <paramref name="units"/> to <paramref name="consumer"/>.</summary>
        public static SimEvent Delivered(long tick, EntityId carrier, EntityId consumer, int units) =>
            new SimEvent(tick, SimEventKinds.WoodDelivered, (long)carrier.Raw, (long)consumer.Raw, units, 0);

        /// <summary><c>wood.dropped</c>: <paramref name="carrier"/> dropped <paramref name="units"/> as piles.</summary>
        public static SimEvent Dropped(long tick, EntityId carrier, int units) =>
            new SimEvent(tick, SimEventKinds.WoodDropped, (long)carrier.Raw, 0, units, 0);

        /// <summary><c>scenery.removed</c>.</summary>
        public static SimEvent Removed(long tick, EntityId scenery, SceneryRemoval reason, int definition) =>
            new SimEvent(tick, SimEventKinds.SceneryRemoved, (long)scenery.Raw, (long)reason, definition, 0);

        /// <summary><c>wood.not-found</c>: <paramref name="carrier"/> found no wood for <paramref name="consumer"/>.</summary>
        public static SimEvent NotFound(long tick, EntityId carrier, EntityId consumer) =>
            new SimEvent(tick, SimEventKinds.WoodNotFound, (long)carrier.Raw, (long)consumer.Raw, 0, 0);

        /// <summary>The id in A (carrier, or the removed scenery).</summary>
        public static EntityId ReadA(in SimEvent e) => EntityId.TryFromRaw((ulong)e.A, out EntityId id) ? id : EntityId.None;

        /// <summary>The id in B (source or consumer).</summary>
        public static EntityId ReadB(in SimEvent e) => EntityId.TryFromRaw((ulong)e.B, out EntityId id) ? id : EntityId.None;

        /// <summary>The amount in C.</summary>
        public static int ReadUnits(in SimEvent e) => (int)e.C;

        /// <summary>The removal reason of a <c>scenery.removed</c>.</summary>
        public static SceneryRemoval ReadReason(in SimEvent e) => (SceneryRemoval)e.B;
    }
}
