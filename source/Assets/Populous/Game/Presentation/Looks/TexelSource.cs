namespace Populous.Presentation.Looks
{
    /// <summary>Where the land texture's palette indices come from (plan F3.19).</summary>
    public enum TexelSource
    {
        /// <summary>An image of the whole map generated on the CPU, 8 – 64 texels per cell (exact, tested texel by texel).</summary>
        CpuImage = 0,

        /// <summary>
        /// Generated per pixel by the terrain shader from the same tables, with the noise interpolated: any density, no
        /// image (the 1.5 patch's terrain detail 64 – 256).
        /// </summary>
        GpuPerPixel = 1,
    }
}
