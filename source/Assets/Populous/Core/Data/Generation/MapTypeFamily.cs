namespace Populous.Data.Generation
{
    /// <summary>The three families of map types (plan F19.6 §3.2).</summary>
    public enum MapTypeFamily : byte
    {
        /// <summary>Terrain first, then the fairest start sites are searched on it (irregular maps).</summary>
        Terrain = 0,

        /// <summary>Starts first on the torus lattice (or in rows), terrain designed round them.</summary>
        Torus = 1,

        /// <summary>Starts first in a ring round the map centre.</summary>
        Centre = 2,
    }
}
