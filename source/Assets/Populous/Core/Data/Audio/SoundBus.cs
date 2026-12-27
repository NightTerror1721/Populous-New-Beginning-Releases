namespace Populous.Data.Audio
{
    /// <summary>The mixer group a sound plays on (plan F14, D8). Music has its own director and no sound definition.</summary>
    public enum SoundBus : byte
    {
        /// <summary>World effects (spells, fights, work, buildings).</summary>
        Effects = 0,

        /// <summary>People and shaman voices (selection, orders, screams, spell calls).</summary>
        Voices = 1,

        /// <summary>Interface clicks, panels, messages, announcements.</summary>
        Ui = 2,

        /// <summary>Ambient beds and spot sounds.</summary>
        Ambience = 3,
    }
}
