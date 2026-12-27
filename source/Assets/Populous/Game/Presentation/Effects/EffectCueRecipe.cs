using System.Collections.Generic;

namespace Populous.Presentation.Effects
{
    /// <summary>What a cue plays: its visuals and the sound F14 plays.</summary>
    public sealed class EffectCueRecipe
    {
        /// <summary>Cue id.</summary>
        public string Cue;

        /// <summary>Sound name of <c>Content/Audio/sounds.json</c> ("original/sp-blast"), or null.</summary>
        public string Sound;

        /// <summary>Sound played instead when the cue point is on water, or null (the whirlwind's dust: 0x2c only
        /// there).</summary>
        public string WaterSound;

        /// <summary>
        /// Alternatives picked at random (cosmetic) instead of <see cref="Sound"/>, or null: the original's "this one or that
        /// one" (a wild man eating: 0x03 or 0xbe).
        /// </summary>
        public string[] Sounds;

        /// <summary>The sound plays once in this many cues (1 = always): the original's per-turn chances (wild man's voice
        /// 1/256).</summary>
        public int SoundOneIn = 1;

        /// <summary>Only when its target is silent (the original's per-turn eating / drinking sounds: one after the other, never stacked).</summary>
        public bool SoundIfSilent;

        /// <summary>
        /// The sound by the kind of the reward list the cue's param names (spell / building / mana), or null: the discovery
        /// announcement's 0x71 for a spell, 0xcc for a building. Played as an interface sound.
        /// </summary>
        public EffectRewardSounds RewardSounds;

        /// <summary>Only for the local tribe: the effect's beneficiary or the unit's owner (the announcement is the finder's alone).</summary>
        public bool LocalOnly;

        /// <summary>Visuals (none = a cue with no look, such as a status hidden by other means).</summary>
        public List<EffectVisual> Visuals = new List<EffectVisual>();
    }
}
