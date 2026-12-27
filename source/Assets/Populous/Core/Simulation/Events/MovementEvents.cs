using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>Movement events 300–305 (plan F7, D32): A = the mover's id, B = a detail.</summary>
    public static class MovementEvents
    {
        /// <summary>The mover arrived; <paramref name="closestOnly"/> when it settled for the closest reachable point.</summary>
        public static SimEvent Arrived(long tick, EntityId id, bool closestOnly) =>
            new SimEvent(tick, SimEventKinds.MoverArrived, (long)id.Raw, closestOnly ? 1 : 0, 0, 0);

        /// <summary>The mover gave up with <paramref name="status"/> (a plan status, or 255 when stuck).</summary>
        public static SimEvent Failed(long tick, EntityId id, int status) =>
            new SimEvent(tick, SimEventKinds.MoverFailed, (long)id.Raw, status, 0, 0);

        /// <summary>The mover stands where its domain cannot be.</summary>
        public static SimEvent MediumLost(long tick, EntityId id) =>
            new SimEvent(tick, SimEventKinds.MediumLost, (long)id.Raw, 0, 0, 0);

        /// <summary>A pushed mover landed, on water (splash) or on land (dust).</summary>
        public static SimEvent Landed(long tick, EntityId id, bool onWater) =>
            new SimEvent(tick, SimEventKinds.MoverLanded, (long)id.Raw, onWater ? 1 : 0, 0, 0);

        /// <summary>
        /// A tribe person was ordered where it cannot walk and stands (A = its tribe, B = its id, C = 1 for a shaman; the
        /// "can't go there" voice).
        /// </summary>
        public static SimEvent Unreachable(long tick, EntityId id, TribeId tribe, bool shaman) =>
            new SimEvent(tick, shaman ? SimEventKinds.ShamanUnreachable : SimEventKinds.MoverUnreachable, tribe.Raw, (long)id.Raw, shaman ? 1 : 0, 0);

        /// <summary>The mover of a movement event.</summary>
        public static EntityId ReadId(in SimEvent simEvent)
        {
            EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id);
            return id;
        }
    }
}
