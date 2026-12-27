using System;

namespace Populous.Simulation.Terrain
{
    /// <summary>Rules over <see cref="ShoreShape"/> masks.</summary>
    public static class ShoreShapes
    {
        /// <summary>
        /// The shape of a 4-bit land mask: bit 0 = the cell, 1 = north (x, z + 1), 2 = north-east (x + 1, z + 1),
        /// 3 = east (x + 1, z); a bit is set when that cell is not open sea.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A mask outside 0 … 15.</exception>
        public static ShoreShape FromMask(int mask)
        {
            if ((uint)mask > (uint)ShoreShape.Land)
            {
                throw new ArgumentOutOfRangeException(nameof(mask), mask, "a shore mask has four bits");
            }

            return (ShoreShape)mask;
        }

        /// <summary>Sea (no land bit), land (all four) or coast (the 14 other shapes).</summary>
        public static TerrainClass ClassOf(ShoreShape shape) => shape switch
        {
            ShoreShape.Sea => TerrainClass.Sea,
            ShoreShape.Land => TerrainClass.Land,
            _ => TerrainClass.Coast,
        };
    }
}
