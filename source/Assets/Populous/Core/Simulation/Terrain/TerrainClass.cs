namespace Populous.Simulation.Terrain
{
    /// <summary>What a cell is, from its <see cref="ShoreShape"/>.</summary>
    public enum TerrainClass : byte
    {
        /// <summary>Open sea: the cell and its three neighbours around the far corner are sea.</summary>
        Sea = 0,

        /// <summary>Coast: some of the four cells are land and some are sea.</summary>
        Coast = 1,

        /// <summary>Land: the four cells are land.</summary>
        Land = 2,
    }
}
