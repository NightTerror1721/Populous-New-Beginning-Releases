namespace Populous.Presentation.Looks
{
    /// <summary>How the terrain texture is sampled.</summary>
    public enum TerrainFilter
    {
        /// <summary>Nearest texel (the software renderer).</summary>
        Point = 0,

        /// <summary>
        /// Bilinear on colours inside each cell, clamped half a texel from its edges (the hardware renderer). The texture
        /// keeps palette indices; the shader looks up the four nearest and blends their colours.
        /// </summary>
        BilinearPerCell = 1,

        /// <summary>
        /// Bilinear on colours across the whole image: the edge texels of a cell blend with the neighbour's, so no line
        /// shows between tiles. An improvement over the hardware renderer, whose tiles are separate textures.
        /// </summary>
        Bilinear = 2,
    }
}
