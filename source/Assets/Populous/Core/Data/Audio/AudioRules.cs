namespace Populous.Data.Audio
{
    /// <summary>
    /// The audio numbers of <c>Content/Audio/audio.json</c>. The interface's sounds (F14.6) and the ambience (F14.7) and the
    /// music (F14.8) are here too.
    /// </summary>
    public sealed class AudioRules
    {
        /// <summary>Voices of the modern profile (the 1.5: 32).</summary>
        public int MaxVoices = 32;

        /// <summary>Voices of the classic profile (the original: 10).</summary>
        public int ClassicMaxVoices = 10;

        /// <summary>Most sounds started in one frame (D13).</summary>
        public int MaxStartsPerFrame = 16;

        /// <summary>The listener is this far ahead of the camera focus along its heading, world units.</summary>
        public int ListenerAhead = 4096;

        /// <summary>Audible range, world units (the original: d² ≤ 0x9000000, 24 cells).</summary>
        public int Range = 12288;

        /// <summary>Fade of a stopped voice, ms (the original ≈ 0.23 s).</summary>
        public int StopFadeMs = 230;

        /// <summary>
        /// A held loop (a cue sent again every turn while its thing lasts: the whirlwind, a burning building) ends when it is
        /// not asked for again within this many ms (our rule: the original stops those loops by hand).
        /// </summary>
        public int LoopHoldMs = 600;

        /// <summary>The sound of each <see cref="UiSound"/> (index = value; null = silent).</summary>
        public string[] Ui = UiSounds.Defaults();

        /// <summary>The ambience (F14.7).</summary>
        public AmbienceRules Ambience = AmbienceRules.Original();

        /// <summary>The music (F14.8).</summary>
        public MusicRules Music = MusicRules.Original();
    }
}
