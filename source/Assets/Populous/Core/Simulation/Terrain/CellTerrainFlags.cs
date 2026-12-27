using System;

namespace Populous.Simulation.Terrain
{
    /// <summary>Flags of a cell's derived terrain data (<see cref="CellTerrain"/>).</summary>
    [Flags]
    public enum CellTerrainFlags : byte
    {
        /// <summary>No flag.</summary>
        None = 0,

        /// <summary>
        /// The cell is split into two triangles along its (1,0)–(0,1) diagonal instead of (0,0)–(1,1). Decided by
        /// <see cref="TerrainAnalysis.UsesAntiDiagonal"/>; the height sampler and the terrain mesh both follow it.
        /// </summary>
        AntiDiagonal = 1,

        /// <summary>Units may not enter or build (level data: the original's no-access layer).</summary>
        NoAccess = 2,

        /// <summary>Derived values are frozen: the analysis keeps the old slope (set by spells, F10).</summary>
        Locked = 4,

        /// <summary>A building's body stands on it (set by the footprint map, plan F9.4): not walkable.</summary>
        Structure = 8,

        /// <summary>
        /// The cell carries the destroyed-land flag (<see cref="ScorchedLand"/>): the analysis keeps it land (slope at least 1)
        /// whatever its heights, as the original keeps the code byte in place of the slope while the flag is set, so lowered
        /// destroyed land is filled to height 1 instead of turning to sea until the flag clears.
        /// </summary>
        DestroyedLand = 16,

        /// <summary>
        /// Scenery that blocks walking stands on it (<c>SceneryRoles.BlocksWalking</c>, skipped by the walk bitmaps): not
        /// walkable.
        /// </summary>
        Obstacle = 32,
    }
}
