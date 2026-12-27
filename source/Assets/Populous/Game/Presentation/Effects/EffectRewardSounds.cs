namespace Populous.Presentation.Effects
{
    /// <summary>A cue's sounds by reward kind (<see cref="EffectCueRecipe.RewardSounds"/>); null = silent for that kind.</summary>
    public sealed class EffectRewardSounds
    {
        /// <summary>A spell reward (in the original: 0x71).</summary>
        public EffectTimedSound[] Spell;

        /// <summary>A building reward (0xce until 97 frames, 0xcd at 73).</summary>
        public EffectTimedSound[] Building;

        /// <summary>Mana or anything else (in the original: 0x71).</summary>
        public EffectTimedSound[] Other;
    }
}
