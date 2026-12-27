namespace Populous.Simulation.Terrain
{
    /// <summary>Told of every region the terrain refresh recomputed (navigation keeps its layers in step, plan F7.2).</summary>
    public interface ITerrainChangeSink
    {
        /// <summary>
        /// The cells whose derived data the refresh recomputed this tick; <paramref name="changedBlocks"/> (null: anywhere
        /// in <paramref name="cells"/>) are the blocks that held the changed points: every real change lies in them or in
        /// their eight neighbours (plan F18.1 P3).
        /// </summary>
        void OnTerrainRefreshed(CellRegion cells, CellBlockSet changedBlocks);
    }
}
