using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a kind of building does (plan F9, D2): file names "housing", "sprog", "auto-occupy", "garrison", "training",
    /// "vehicles", "near-exempt", "coastal", "level-only". They replace the original's per-type flags.
    /// </summary>
    [Flags]
    public enum BuildingRoles : ushort
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Adds its <see cref="BuildingDefinition.Housing"/> to its tribe's population cap.</summary>
        Housing = 1,

        /// <summary>Grows new braves from its occupants (F9.9).</summary>
        Sprog = 2,

        /// <summary>Idle braves at its door go in by themselves (F9.9).</summary>
        AutoOccupy = 4,

        /// <summary>A guard tower: followers go in to guard it (F11.7).</summary>
        Garrison = 8,

        /// <summary>Trains people into another kind (F11.1).</summary>
        Training = 16,

        /// <summary>Builds vehicles (F12).</summary>
        Vehicles = 32,

        /// <summary>Placement skips the near-own-building rule (the tower, D26).</summary>
        NearExempt = 64,

        /// <summary>Needs the coast: its water-side cells and the wider near-own ring (the boathouse).</summary>
        Coastal = 128,

        /// <summary>Placed by levels only: never in build mode nor placement (vault, prison; D20).</summary>
        LevelOnly = 256,

        /// <summary>Never catches fire (vault).</summary>
        Fireproof = 512,

        /// <summary>
        /// Its body's ground always stays as it is (vault, prison; Krampus's rule, round 6 of F12.5): no spell, tool or
        /// settling moves the height points under its body cells (<c>Terrain.HeightLayer</c> pins), so it never sinks in water
        /// nor explodes on uneven land.
        /// </summary>
        LevelGround = 1024,

        /// <summary>
        /// A prison (the original building type 19): a shaman placed on it at the start is held there (state 42), and its
        /// attackers stand round it instead of at the door.
        /// </summary>
        Prison = 2048,

        /// <summary>
        /// People who cannot go in at once line up around it in a door queue (<c>DoorQueue</c>).
        /// </summary>
        DoorQueue = 4096,

        /// <summary>
        /// A worship site (the vault of knowledge, plan F12.5): people worship inside it, a shaman in it counts for its trigger
        /// and its worshipper fires it; its worship block is <see cref="WorshipSiteDefinition.Vault"/>.
        /// </summary>
        WorshipSite = 8192,
    }
}
