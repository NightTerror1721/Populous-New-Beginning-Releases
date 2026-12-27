using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Payload of <c>building.destroyed</c> (plan F9.11, D24): who, why and where, for the views (debris, wreck, scorch,
    /// smoke) and later the statistics and scripts. A = building id (raw); B = definition | owner &lt;&lt; 16 | cause &lt;&lt; 24
    /// | quarter &lt;&lt; 32 | seed &lt;&lt; 40; C = anchor x | z &lt;&lt; 16; D = the unit that caused it (raw), or none.
    /// </summary>
    public readonly struct BuildingDestroyedEvent
    {
        private BuildingDestroyedEvent(EntityId building, DefinitionIndex definition, TribeId owner, CollapseCause cause, EntityId by, CellCoord anchor,
            byte quarter, byte seed)
        {
            Building = building;
            Definition = definition;
            Owner = owner;
            Cause = cause;
            By = by;
            Anchor = anchor;
            Quarter = quarter;
            Seed = seed;
        }

        /// <summary>The building (no longer alive).</summary>
        public EntityId Building { get; }

        /// <summary>Its definition when it went.</summary>
        public DefinitionIndex Definition { get; }

        /// <summary>Its owner.</summary>
        public TribeId Owner { get; }

        /// <summary>Why.</summary>
        public CollapseCause Cause { get; }

        /// <summary>The unit that caused it, or none.</summary>
        public EntityId By { get; }

        /// <summary>Its anchor cell.</summary>
        public CellCoord Anchor { get; }

        /// <summary>Its heading in quarter turns.</summary>
        public byte Quarter { get; }

        /// <summary>A per-building seed for the view's debris.</summary>
        public byte Seed { get; }

        /// <summary>The event for <paramref name="building"/>.</summary>
        public static SimEvent Create(long tick, EntityId building, in BuildingData data, CellCoord anchor, int quarter, EntityId by) =>
            new SimEvent(tick, SimEventKinds.BuildingDestroyed, unchecked((long)building.Raw),
                (long)(ushort)data.Definition.Value | ((long)(byte)data.Owner.Raw << 16) | ((long)(byte)data.CollapseCause << 24) | ((long)(quarter & 3) << 32)
                | ((long)(byte)data.TurnSeed << 40),
                (long)(uint)(anchor.X & 0xFFFF) | ((long)(anchor.Z & 0xFFFF) << 16), unchecked((long)by.Raw));

        /// <summary>Reads the payload.</summary>
        public static BuildingDestroyedEvent Read(in SimEvent simEvent)
        {
            EntityId building = EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId b) ? b : EntityId.None;
            EntityId by = EntityId.TryFromRaw(unchecked((ulong)simEvent.D), out EntityId u) ? u : EntityId.None;
            long packed = simEvent.B;
            return new BuildingDestroyedEvent(building, DefinitionIndex.FromInt((int)(packed & 0xFFFF)), TribeId.FromRaw((int)((packed >> 16) & 0xFF)),
                (CollapseCause)((packed >> 24) & 0xFF), by, new CellCoord((short)(simEvent.C & 0xFFFF), (short)((simEvent.C >> 16) & 0xFFFF)),
                (byte)((packed >> 32) & 3), (byte)((packed >> 40) & 0xFF));
        }
    }
}
