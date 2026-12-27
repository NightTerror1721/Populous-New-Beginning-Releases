namespace Populous.Data.Generation
{
    /// <summary>
    /// The terrain algorithm of a map type (plan F19.6 §3.5). <see cref="Prepare"/> builds its noise fields once per
    /// attempt; then the generator asks the land potential of every cell (the coast is its land-% percentile), the height
    /// of every land cell, and lets it carve inland water. All values are integers (Q16 where fractional).
    /// </summary>
    public interface IMapTypeAlgorithm
    {
        /// <summary>Builds the fields of this attempt (starts are known for torus and centre types).</summary>
        void Prepare(MapGenContext context);

        /// <summary>Land potential of cell (x, z), Q16: higher = land.</summary>
        int Potential(int x, int z);

        /// <summary>Height of land cell (x, z) in game units, given its distance to the coast and its potential.</summary>
        int Height(int x, int z, int coastDistance, int potential);

        /// <summary>Carves lakes, ponds, oases, canals and rivers (may do nothing).</summary>
        void CarveWater(WaterCarver water);

        /// <summary>True when the algorithm applies coast irregularity itself (else <see cref="SharedLayers.Coast"/> does).</summary>
        bool ShapesCoast { get; }

        /// <summary>True when the algorithm raises its own mountains from the mountain factor (else the shared crests do).</summary>
        bool HasMountains { get; }

        /// <summary>False when the shape fixes the land by design (fjords, caldera): the land % control does nothing.</summary>
        bool UsesLandPercent { get; }
    }
}
