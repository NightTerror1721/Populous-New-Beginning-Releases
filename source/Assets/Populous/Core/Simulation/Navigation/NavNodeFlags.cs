using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>What a layer's classifier says about one node (half cell).</summary>
    [Flags]
    public enum NavNodeFlags : byte
    {
        /// <summary>No flag.</summary>
        None = 0,

        /// <summary>The layer's medium can be here (land: walkable; water: the whole node at sea level). The hull clearance is checked apart.</summary>
        Usable = 1,

        /// <summary>The node centre is above sea level (exact surface).</summary>
        Land = 2,

        /// <summary>The cell is no-access (level data).</summary>
        NoAccess = 4,

        /// <summary>Land, but too steep to walk (land layers).</summary>
        Steep = 8,

        /// <summary>A building's body covers the cell (plan F9.4): land layers do not walk it.</summary>
        Structure = 16,

        /// <summary>Scenery that blocks walking stands on the cell (the stone head and its looks): land layers do not walk it.</summary>
        Obstacle = 32,
    }
}
