namespace Populous.Data.Definitions
{
    /// <summary>How a mover's height is set each tick.</summary>
    public enum HeightMode : byte
    {
        /// <summary>On the terrain.</summary>
        Ground = 0,

        /// <summary>At sea level.</summary>
        SeaSurface = 1,

        /// <summary>Toward a cruise height above the ground (D15).</summary>
        Flight = 2,
    }
}
