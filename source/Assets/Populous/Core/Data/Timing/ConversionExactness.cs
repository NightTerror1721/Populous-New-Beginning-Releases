namespace Populous.Data.Timing
{
    /// <summary>Whether a <see cref="TickConverter"/> maps its source unit to a whole number of ticks.</summary>
    public enum ConversionExactness : byte
    {
        /// <summary>Ticks per source unit is a whole number (the original's 12 per second at 48: ×4). Every conversion is exact.</summary>
        Exact = 0,

        /// <summary>Not a whole number (e.g. a 10 per second source at 48): durations round to the nearest tick.</summary>
        Rounded = 1,
    }
}
