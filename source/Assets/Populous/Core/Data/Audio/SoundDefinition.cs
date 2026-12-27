using System;

namespace Populous.Data.Audio
{
    /// <summary>
    /// One sound of <c>Content/Audio/sounds.json</c> (plan F14.2, D1): what plays (its clip variants) and how (volume,
    /// priority, pitch jitter, bus, space, loop, de-dupe). The originals are named <c>original/&lt;1.5 event&gt;</c>; mods
    /// and campaigns add sounds or override them by id.
    /// </summary>
    public sealed class SoundDefinition
    {
        /// <summary>Default <see cref="Volume"/>.</summary>
        public const int DefaultVolume = 127;

        /// <summary>Highest volume (the original's message sounds use 128).</summary>
        public const int MaxVolume = 128;

        /// <summary>Default <see cref="Priority"/>.</summary>
        public const int DefaultPriority = 128;

        /// <summary>Largest <see cref="PitchJitter"/>, percent.</summary>
        public const int MaxPitchJitter = 50;

        /// <summary>Id ("original/chop-wood", "mymod/roar").</summary>
        public string Id = string.Empty;

        /// <summary>The original's id of an original sound (−1 = not in the original: ours, a mod's or one the 1.5
        /// added).</summary>
        public int Original = -1;

        /// <summary>Clip keys (paths under the audio art without extension), picked uniformly; empty = silent.</summary>
        public string[] Clips = Array.Empty<string>();

        /// <summary>
        /// Clips heard when the source belongs to another tribe than the local player's (D7: the enemy shaman's voices);
        /// empty = <see cref="Clips"/> for everyone.
        /// </summary>
        public string[] OtherClips = Array.Empty<string>();

        /// <summary>Volume 0 … <see cref="MaxVolume"/> (the original's scale).</summary>
        public int Volume = DefaultVolume;

        /// <summary>Priority 0 … 255: the voice allocator keeps the highest (D4).</summary>
        public int Priority = DefaultPriority;

        /// <summary>Pitch jitter, percent ±, drawn per play (0, 5, 8, 10 in the original).</summary>
        public int PitchJitter;

        /// <summary>Mixer group.</summary>
        public SoundBus Bus;

        /// <summary>Positional or fixed.</summary>
        public SoundSpace Space;

        /// <summary>Loops until stopped (or until its source is gone).</summary>
        public bool Loop;

        /// <summary>Only one voice of this group per source (null = none; the original's own-shaman spell voices).</summary>
        public string ExclusiveGroup;

        /// <summary>A new play of this sound within this many ms of the last start is dropped (0 = never; fixed sounds 250).</summary>
        public int CooldownMs;

        /// <summary>
        /// The original's owner filter (−1 = none). Kept as data for the director (F14.3).
        /// </summary>
        public int OwnerFilter = -1;

        /// <summary>Always audible from the local player's shaman, however far (the original: the affirm 0x19, clamped to ¾ of
        /// the range).</summary>
        public bool OwnShamanAlwaysAudible;

        /// <summary>Audible range in world units (0 = <see cref="AudioRules.Range"/>).</summary>
        public int Range;

        /// <summary>A copy with its own arrays (a mod layer never edits the base).</summary>
        public SoundDefinition Clone()
        {
            var copy = (SoundDefinition)MemberwiseClone();
            copy.Clips = (string[])Clips.Clone();
            copy.OtherClips = (string[])OtherClips.Clone();
            return copy;
        }
    }
}
