namespace Populous.Core.Spatial
{
    /// <summary>Supported map sizes, in cells per side (square maps, powers of two). The value is the cell count.</summary>
    public enum MapSize
    {
        /// <summary>64 × 64 cells.</summary>
        Small = 64,

        /// <summary>128 × 128 cells: the original game's only size.</summary>
        Medium = 128,

        /// <summary>256 × 256 cells.</summary>
        Large = 256,

        /// <summary>512 × 512 cells (plan F18.1 P1): 2^26 sub-units a side, squared distances at most 2^51.</summary>
        Huge = 512,
    }
}
