namespace Populous.Presentation.Effects
{
    /// <summary>How a cue's sound plays (<see cref="IEffectSounds.Play"/>).</summary>
    [System.Flags]
    public enum EffectSoundFlags : byte
    {
        /// <summary>Plays until it ends (a loop: until <see cref="IEffectSounds.Stop"/>, its target is gone or out of range).</summary>
        None = 0,

        /// <summary>A loop that lasts while the cue keeps coming (each turn).</summary>
        Held = 1,

        /// <summary>Only when nothing else is sounding from the target (set while a sound plays on it).</summary>
        IfSilent = 2,

        /// <summary>Not placed in the world: an interface sound at full volume (the discovery announcement).</summary>
        Interface = 4,
    }
}
