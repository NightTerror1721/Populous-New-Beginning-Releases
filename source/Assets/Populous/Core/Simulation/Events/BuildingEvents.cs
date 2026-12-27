using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed views of the building events (plan F9.6, F9.7): <c>building.placed</c>, <c>removed</c>, <c>started</c>,
    /// <c>stage</c>, <c>completed</c> carry A = building id (raw), B = definition index, C = owner, D = stage;
    /// <c>building.refused</c> carries A = tribe, B = definition index, C = anchor (x | z &lt;&lt; 16), D = reason;
    /// <c>building.dismantle</c> carries A = building id, B = definition index, C = owner, D = 1 on / 0 off.
    /// </summary>
    public static class BuildingEvents
    {
        /// <summary>An event about one building.</summary>
        public static SimEvent Create(long tick, SimEventKind kind, EntityId building, in BuildingData data) =>
            new SimEvent(tick, kind, unchecked((long)building.Raw), data.Definition.Value, data.Owner.Raw, data.Stage);

        /// <summary>A plan the rules refused.</summary>
        public static SimEvent Refused(long tick, TribeId tribe, DefinitionIndex building, CellCoord anchor, PlacementReason reason) =>
            new SimEvent(tick, SimEventKinds.BuildingRefused, tribe.Raw, building.Value, (anchor.X & 0xFFFF) | ((long)(anchor.Z & 0xFFFF) << 16), (long)reason);

        /// <summary><c>building.dismantle</c>: <paramref name="building"/>'s dismantle mode turned <paramref name="on"/> or off.</summary>
        public static SimEvent Dismantle(long tick, EntityId building, in BuildingData data, bool on) =>
            new SimEvent(tick, SimEventKinds.BuildingDismantle, unchecked((long)building.Raw), data.Definition.Value, data.Owner.Raw, on ? 1 : 0);

        /// <summary>The building of an event about one building.</summary>
        public static EntityId ReadBuilding(in SimEvent simEvent) =>
            EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId id) ? id : EntityId.None;

        /// <summary>The reason of a <c>building.refused</c>.</summary>
        public static PlacementReason ReadReason(in SimEvent simEvent) => (PlacementReason)simEvent.D;
    }
}
