namespace Populous.Conversion.Pack
{
    /// <summary>What a stored picture shows outside its borders. The values are written in the pack: never renumber them.</summary>
    public enum PackImageWrap
    {
        /// <summary>Its last row or column.</summary>
        Clamp = 0,

        /// <summary>Itself again.</summary>
        Repeat = 1,
    }
}
