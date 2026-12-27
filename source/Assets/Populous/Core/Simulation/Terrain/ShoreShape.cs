using System;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Shape of the coast at a cell: which of the four cells that meet at the cell's far corner (the cell itself and its
    /// neighbours to the north, north-east and east) are land, i.e. not open sea (a cell is open sea when its slope is 0). 0 =
    /// all four are sea, 15 = all are land, the 14 other masks are coast shapes. The original keeps a 16-entry shape code per
    /// mask instead.
    /// </summary>
    [Flags]
    public enum ShoreShape : byte
    {
        /// <summary>The cell and its three neighbours are open sea.</summary>
        Sea = 0,

        /// <summary>The cell itself (x, z) is land.</summary>
        LandHere = 1,

        /// <summary>The cell to the north (x, z + 1) is land.</summary>
        LandNorth = 2,

        /// <summary>The cell to the north-east (x + 1, z + 1) is land.</summary>
        LandNorthEast = 4,

        /// <summary>The cell to the east (x + 1, z) is land.</summary>
        LandEast = 8,

        /// <summary>The cell and its three neighbours are land.</summary>
        Land = LandHere | LandNorth | LandNorthEast | LandEast,
    }
}
