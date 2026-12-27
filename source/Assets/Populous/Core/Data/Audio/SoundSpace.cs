namespace Populous.Data.Audio
{
    /// <summary>Where a sound is heard from.</summary>
    public enum SoundSpace : byte
    {
        /// <summary>From its source in the world: range, gain and pan from the listener (plan F14.4).</summary>
        Positional = 0,

        /// <summary>No position: full volume, centred (interface, announcements, ambient beds; flag 1).</summary>
        Fixed = 1,
    }
}
