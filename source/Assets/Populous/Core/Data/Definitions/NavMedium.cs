namespace Populous.Data.Definitions
{
    /// <summary>What a navigation layer moves on (plan F7, D2). A new medium needs one node classifier.</summary>
    public enum NavMedium : byte
    {
        /// <summary>Walkable land.</summary>
        Land = 0,

        /// <summary>Open water at sea level.</summary>
        Water = 1,
    }
}
