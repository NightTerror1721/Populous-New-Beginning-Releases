using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Vehicles
{
    /// <summary>Vehicle events (plan F12, D12: 800–829).</summary>
    public static class VehicleEvents
    {
        /// <summary>801 vehicle.boarded: A vehicle raw, B unit raw, C seat.</summary>
        public static readonly SimEventKind Boarded = new SimEventKind(801);

        /// <summary>802 vehicle.left: A vehicle raw, B unit raw, C 1 when forced (thrown out), D 1 when it jumped toward a valid point.</summary>
        public static readonly SimEventKind Left = new SimEventKind(802);

        /// <summary>803 vehicle.owner-changed: A vehicle raw, B new tribe raw, C old tribe raw.</summary>
        public static readonly SimEventKind OwnerChanged = new SimEventKind(803);

        /// <summary>804 vehicle.wrecked: A vehicle raw, B owner raw, C how (<see cref="WreckSink"/>, <see cref="WreckRise"/>).</summary>
        public static readonly SimEventKind Wrecked = new SimEventKind(804);

        /// <summary>805 vehicle.destroyed: A vehicle raw, B owner raw, C 1 when it blew up (its wreck effect), 0 sunk.</summary>
        public static readonly SimEventKind Destroyed = new SimEventKind(805);

        /// <summary>806 vehicle.hut-started: A hut raw, B owner raw (its first wood for a vehicle came in).</summary>
        public static readonly SimEventKind HutStarted = new SimEventKind(806);

        /// <summary>807 vehicle.made: A vehicle raw, B hut raw, C owner raw.</summary>
        public static readonly SimEventKind Made = new SimEventKind(807);

        /// <summary>A vehicle hut got its first wood for a vehicle.</summary>
        public static SimEvent HutStartedEvent(long tick, EntityId hut, TribeId owner) =>
            new SimEvent(tick, HutStarted, unchecked((long)hut.Raw), owner.Raw, 0, 0);

        /// <summary>A vehicle hut made a vehicle.</summary>
        public static SimEvent MadeEvent(long tick, EntityId vehicle, EntityId hut, TribeId owner) =>
            new SimEvent(tick, Made, unchecked((long)vehicle.Raw), unchecked((long)hut.Raw), owner.Raw, 0);

        /// <summary>Wreck kind: a boat sinking on water.</summary>
        public const int WreckSink = 0;

        /// <summary>Wreck kind: rising to burst (a balloon) or blowing up at once (a boat on land).</summary>
        public const int WreckRise = 1;

        /// <summary>A vehicle's life ran out.</summary>
        public static SimEvent WreckedEvent(long tick, EntityId vehicle, TribeId owner, int how) =>
            new SimEvent(tick, Wrecked, unchecked((long)vehicle.Raw), owner.Raw, how, 0);

        /// <summary>A vehicle was removed by its death.</summary>
        public static SimEvent DestroyedEvent(long tick, EntityId vehicle, TribeId owner, bool exploded) =>
            new SimEvent(tick, Destroyed, unchecked((long)vehicle.Raw), owner.Raw, exploded ? 1 : 0, 0);

        /// <summary>A unit boarded.</summary>
        public static SimEvent BoardedEvent(long tick, EntityId vehicle, EntityId unit, int seat) =>
            new SimEvent(tick, Boarded, unchecked((long)vehicle.Raw), unchecked((long)unit.Raw), seat, 0);

        /// <summary>A unit left.</summary>
        public static SimEvent LeftEvent(long tick, EntityId vehicle, EntityId unit, bool forced, bool valid) =>
            new SimEvent(tick, Left, unchecked((long)vehicle.Raw), unchecked((long)unit.Raw), forced ? 1 : 0, valid ? 1 : 0);

        /// <summary>A vehicle changed hands.</summary>
        public static SimEvent OwnerChangedEvent(long tick, EntityId vehicle, TribeId now, TribeId was) =>
            new SimEvent(tick, OwnerChanged, unchecked((long)vehicle.Raw), now.Raw, was.Raw, 0);

        /// <summary>The event's vehicle (A).</summary>
        public static EntityId ReadVehicle(in SimEvent simEvent) =>
            EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId id) ? id : EntityId.None;

        /// <summary>The event's unit (B) of a boarded or left event.</summary>
        public static EntityId ReadUnit(in SimEvent simEvent) =>
            EntityId.TryFromRaw(unchecked((ulong)simEvent.B), out EntityId id) ? id : EntityId.None;

        /// <summary>Name of a vehicle event kind, or null for another kind.</summary>
        public static string NameOf(SimEventKind kind)
        {
            switch (kind.Value)
            {
                case 801:
                    return "vehicle.boarded";
                case 802:
                    return "vehicle.left";
                case 803:
                    return "vehicle.owner-changed";
                case 804:
                    return "vehicle.wrecked";
                case 805:
                    return "vehicle.destroyed";
                case 806:
                    return "vehicle.hut-started";
                case 807:
                    return "vehicle.made";
                default:
                    return null;
            }
        }
    }
}
