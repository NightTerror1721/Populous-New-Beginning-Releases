namespace Populous.Simulation.Entities
{
    /// <summary>The initial and maximum capacity of every pool of a match (plan F5, D2).</summary>
    public readonly struct EntityCapacities
    {
        /// <summary>The capacities of the three pools of F5.</summary>
        public EntityCapacities(EntityPoolSettings units, EntityPoolSettings buildings, EntityPoolSettings scenery,
            EntityPoolSettings? vehicles = null, EntityPoolSettings? effects = null)
        {
            Effects = effects ?? new EntityPoolSettings(256, EntityPoolSettings.IdSpace);
            Vehicles = vehicles ?? new EntityPoolSettings(64, EntityPoolSettings.IdSpace);
            Units = units;
            Buildings = buildings;
            Scenery = scenery;
        }

        /// <summary>People and other units.</summary>
        public EntityPoolSettings Units { get; }

        /// <summary>Buildings.</summary>
        public EntityPoolSettings Buildings { get; }

        /// <summary>Trees, rocks, heads and other scenery.</summary>
        public EntityPoolSettings Scenery { get; }

        /// <summary>The vehicles pool (plan F7.7).</summary>
        public EntityPoolSettings Vehicles { get; }

        /// <summary>Effects (plan F10.2): level placements plus room for spells.</summary>
        public EntityPoolSettings Effects { get; }

        /// <summary>One page for every pool, the id space as ceiling: for tests and empty matches.</summary>
        public static EntityCapacities Minimal => new EntityCapacities(
            new EntityPoolSettings(1, EntityPoolSettings.IdSpace),
            new EntityPoolSettings(1, EntityPoolSettings.IdSpace),
            new EntityPoolSettings(1, EntityPoolSettings.IdSpace));
    }
}
