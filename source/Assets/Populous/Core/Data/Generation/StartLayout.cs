namespace Populous.Data.Generation
{
    /// <summary>How the starts are placed (plan F19.6 §3.3 stage 1).</summary>
    public enum StartLayout : byte
    {
        /// <summary>By family: Search, Lattice or Ring.</summary>
        Auto = 0,

        /// <summary>start_i = p0 + i·(1, b)/k·side on the torus.</summary>
        Lattice = 1,

        /// <summary>A ring round the map centre.</summary>
        Ring = 2,

        /// <summary>Two rows, one team per land band (strait).</summary>
        Rows = 3,

        /// <summary>Searched on the generated terrain (§3.4).</summary>
        Search = 4,
    }
}
