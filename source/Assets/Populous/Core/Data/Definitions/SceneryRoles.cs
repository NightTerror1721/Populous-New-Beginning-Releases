using System;

namespace Populous.Data.Definitions
{
    /// <summary>What people may do with a kind of scenery (plan F8.4, F8.5): file names "tree", "pile", "edible", "stare-target", "blocks-building", "worship-site", "fire", "burnable", "blocks-walking", "level-ground", "unpickable".</summary>
    [Flags]
    public enum SceneryRoles : ushort
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>A tree: chopped for wood, regrows (F8.5).</summary>
        Tree = 1,

        /// <summary>A wood pile (F8.5).</summary>
        Pile = 2,

        /// <summary>Wild people eat it (plants and trees; the original's type flag 1).</summary>
        Edible = 4,

        /// <summary>Wild people stop and stare at it (the stone head).</summary>
        StareTarget = 8,

        /// <summary>No plan may cover it (portal, island, bridge…).</summary>
        BlocksBuilding = 16,

        /// <summary>People may worship at it (stone heads, totems, obelisks, gargoyles; plan F10.7).</summary>
        WorshipSite = 32,

        /// <summary>A fire on the ground (scenery model 10): burns for its turns, its size in <c>Growth</c> (Ignition.Kindle).</summary>
        Fire = 64,

        /// <summary>Fire takes it (plants, wood piles).</summary>
        Burnable = 128,

        /// <summary>
        /// Nobody walks into its cell (which the walk bitmaps skip): the cell is not walkable while it stands.
        /// </summary>
        BlocksWalking = 256,

        /// <summary>
        /// The ground of its cell always stays as it is (the worship sites; Krampus's rule, round 6 of F12.5): no spell, tool
        /// or settling moves the four height points of the cell it stands on (<c>Terrain.HeightLayer</c> pins).
        /// </summary>
        LevelGround = 512,

        /// <summary>
        /// The pointer ignores it: no hover outline, no picking for orders or info popups (the reincarnation site's pillars).
        /// </summary>
        Unpickable = 1024,
    }
}
