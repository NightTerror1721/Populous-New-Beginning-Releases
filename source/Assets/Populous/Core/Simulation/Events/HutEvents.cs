using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Payloads of the hut events (plan F9.9): <c>building.entered</c> and <c>building.left</c> (A the building, B the unit),
    /// <c>unit.born</c> (A the new unit, B the building it came from). <c>building.upgraded</c> uses
    /// <see cref="BuildingEvents.Create"/>.
    /// </summary>
    public static class HutEvents
    {
        /// <summary>A unit went into or came out of a building.</summary>
        public static SimEvent Occupant(long tick, SimEventKind kind, EntityId building, EntityId unit) =>
            new SimEvent(tick, kind, unchecked((long)building.Raw), unchecked((long)unit.Raw), 0, 0);

        /// <summary>A new brave grew in <paramref name="building"/>.</summary>
        public static SimEvent Born(long tick, EntityId unit, EntityId building) =>
            new SimEvent(tick, SimEventKinds.UnitBorn, unchecked((long)unit.Raw), unchecked((long)building.Raw), 0, 0);

        /// <summary>The building of an occupant event, or the new unit of <c>unit.born</c>.</summary>
        public static EntityId ReadA(in SimEvent simEvent) =>
            EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId id) ? id : EntityId.None;

        /// <summary>The unit of an occupant event, or the building of <c>unit.born</c>.</summary>
        public static EntityId ReadB(in SimEvent simEvent) =>
            EntityId.TryFromRaw(unchecked((ulong)simEvent.B), out EntityId id) ? id : EntityId.None;
    }
}
