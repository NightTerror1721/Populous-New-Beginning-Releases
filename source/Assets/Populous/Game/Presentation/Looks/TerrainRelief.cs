namespace Populous.Presentation.Looks
{
    /// <summary>Where the light column of a texel gets its relief.</summary>
    public enum TerrainRelief
    {
        /// <summary>Shade + disp / 4 (the software generator).</summary>
        SoftwareDisp = 0,

        /// <summary>Shade + (b(p + (1, 1)) − b(p)) / 4, b = the disp map (the hardware tile generator).</summary>
        DiagonalBump = 1,
    }
}
