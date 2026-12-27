using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.UnitStare"/> (plan F8, D22): a wild person started staring at something.
    /// A = unit id (raw), B = target id (raw).
    /// </summary>
    public static class UnitStareEvent
    {
        /// <summary>The event for <paramref name="unit"/> staring at <paramref name="target"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, EntityId unit, EntityId target) =>
            new SimEvent(tick, SimEventKinds.UnitStare, (long)unit.Raw, (long)target.Raw, 0, 0);

        /// <summary>The unit.</summary>
        public static EntityId ReadUnit(in SimEvent simEvent) => EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id) ? id : EntityId.None;

        /// <summary>What it stares at.</summary>
        public static EntityId ReadTarget(in SimEvent simEvent) => EntityId.TryFromRaw((ulong)simEvent.B, out EntityId id) ? id : EntityId.None;
    }
}
