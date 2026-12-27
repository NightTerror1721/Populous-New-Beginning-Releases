using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The parts of a building's info popup (plan F9, D22; drawn in F9.12): file names "occupants", "builders", "wood",
    /// "growth-bar", "upgrade-bar", "training-bar", "vehicle-wood", "worship", "prisoners", "owner-icon".
    /// </summary>
    [Flags]
    public enum InfoModules : ushort
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>A row of occupant slots.</summary>
        Occupants = 1,

        /// <summary>A row of builder slots.</summary>
        Builders = 2,

        /// <summary>A row of wood logs.</summary>
        Wood = 4,

        /// <summary>The growth bar of a hut.</summary>
        GrowthBar = 8,

        /// <summary>The upgrade bar of a hut.</summary>
        UpgradeBar = 16,

        /// <summary>The training bar.</summary>
        TrainingBar = 32,

        /// <summary>Wood toward the next vehicle.</summary>
        VehicleWood = 64,

        /// <summary>Worship slots (vault of knowledge).</summary>
        Worship = 128,

        /// <summary>People held inside (prison).</summary>
        Prisoners = 256,

        /// <summary>The owner's icon.</summary>
        OwnerIcon = 512,
    }
}
