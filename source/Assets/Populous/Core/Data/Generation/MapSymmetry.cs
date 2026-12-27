namespace Populous.Data.Generation
{
    /// <summary>How a generated map repeats for its players (plan F19.6 §3.1).</summary>
    public enum MapSymmetry : byte
    {
        /// <summary>By family: free for terrain types, translation for torus types, rotation for centre types.</summary>
        Auto = 0,

        /// <summary>Same terrain round every start, shifted along the start lattice (the torus' own symmetry).</summary>
        Translation = 1,

        /// <summary>Same terrain turned round the map centre (centre types).</summary>
        Rotation = 2,

        /// <summary>No symmetry: fairness is measured and the best of up to 8 attempts is kept.</summary>
        Free = 3,
    }
}
