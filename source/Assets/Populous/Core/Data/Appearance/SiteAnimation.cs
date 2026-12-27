namespace Populous.Data.Appearance
{
    /// <summary>
    /// What a worship site's look does with its keyframes in one state (presentation only).
    /// </summary>
    public enum SiteAnimation : byte
    {
        /// <summary>Leaves the frame as it is (JSON "none").</summary>
        None = 0,

        /// <summary>Shows one frame and stops, unless it already holds or plays to one (JSON "hold").</summary>
        Hold = 1,

        /// <summary>Plays on until the frame before the given one, then holds the given one (JSON "play-to").</summary>
        PlayTo = 2,

        /// <summary>Plays the keyframes round and round (JSON "loop").</summary>
        Loop = 3,
    }
}
