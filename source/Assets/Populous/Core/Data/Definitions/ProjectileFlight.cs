namespace Populous.Data.Definitions
{
    /// <summary>How a projectile moves each turn toward its aim (plan F10.11, F11.7).</summary>
    public enum ProjectileFlight : byte
    {
        /// <summary>
        /// As the shaman's fireball: its speed along the ground and half of it up or down, split by the pitch.
        /// </summary>
        Fireball = 0,

        /// <summary>A straight 3D line at its speed (the firewarrior's shot).</summary>
        Straight = 1,
    }
}
