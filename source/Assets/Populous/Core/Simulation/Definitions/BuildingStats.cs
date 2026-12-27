using Populous.Data.Definitions;

namespace Populous.Simulation.Definitions
{
    /// <summary>A building definition in simulation form (plan F9.2): the numbers systems read every tick and its turned footprint.</summary>
    public readonly struct BuildingStats
    {
        internal BuildingStats(BuildingDefinition definition, FootprintStats footprint, bool isUpgradeStage, FootprintStats[] lookFootprints = null)
        {
            Definition = definition;
            Footprint = footprint;
            _lookFootprints = lookFootprints ?? System.Array.Empty<FootprintStats>();
            IsUpgradeStage = isUpgradeStage;
        }

        /// <summary>The definition (every field of plan F9 D2).</summary>
        public BuildingDefinition Definition { get; }

        /// <summary>The definition's id ("hut").</summary>
        public string Id => Definition.Id;

        /// <summary>Its footprint, four headings.</summary>
        public FootprintStats Footprint { get; }

        private readonly FootprintStats[] _lookFootprints;

        /// <summary>The footprint of choice <paramref name="choice"/> of the building's look (<see cref="Footprint"/> without one).</summary>
        public FootprintStats LookFootprint(int choice) =>
            _lookFootprints != null && choice >= 0 && choice < _lookFootprints.Length ? _lookFootprints[choice] : Footprint;

        /// <summary>What it does.</summary>
        public BuildingRoles Roles => Definition.Roles;

        /// <summary>People it adds to its tribe's population cap (role housing; 0 otherwise).</summary>
        public int Housing => (Definition.Roles & BuildingRoles.Housing) != 0 ? Definition.Housing : 0;

        /// <summary>Occupants it takes.</summary>
        public int Room => Definition.Room;

        /// <summary>Wood units to build it.</summary>
        public int WoodCost => Definition.WoodCost;

        public bool IsUpgradeStage { get; }

        /// <summary>True when it has every role of <paramref name="roles"/>.</summary>
        public bool Has(BuildingRoles roles) => (Definition.Roles & roles) == roles;
    }
}
