namespace Populous.Conversion.Pack
{
    /// <summary>How a stored picture is sampled. The values are written in the pack: never renumber them.</summary>
    public enum PackImageFilter
    {
        /// <summary>Hard pixels.</summary>
        Point = 0,

        /// <summary>Smoothed.</summary>
        Bilinear = 1,
    }
}
