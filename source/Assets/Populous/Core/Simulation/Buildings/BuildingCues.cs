using System;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Cues of buildings the simulation emits itself. Interned when the content compiles, like <see cref="Fire.FireCues"/>; the
    /// presentation recipes in effects.json say what they look and sound like.
    /// </summary>
    public sealed class BuildingCues
    {
        /// <summary>
        /// A hut grew a brave: effect 60 at the door, its look set to anim 0x5a1 (row 0x29, 8 frames, not the sparkle), life
        /// 16, and sound 0x28 for the hut's own player, at the door point.
        /// </summary>
        public const string BirthCue = "hut-birth";

        /// <summary>A builder starts hammering at a building under construction (in the original: sound 0x14).</summary>
        public const string HammerCue = "build-hammer";

        /// <summary>A builder lands a levelling hop on a point of the site (in the original: sound 2).</summary>
        public const string FlattenCue = "build-flatten";

        /// <summary>Every cue name, for content checks.</summary>
        public static readonly string[] Names = { BirthCue, HammerCue, FlattenCue };

        /// <summary>The cues interned by <paramref name="intern"/>.</summary>
        public BuildingCues(Func<string, int> intern)
        {
            if (intern == null)
            {
                throw new ArgumentNullException(nameof(intern));
            }

            Birth = intern(BirthCue);
            Hammer = intern(HammerCue);
            Flatten = intern(FlattenCue);
        }

        /// <summary>The hut birth cue.</summary>
        public int Birth { get; }

        /// <summary>The hammer cue.</summary>
        public int Hammer { get; }

        /// <summary>The levelling hop cue.</summary>
        public int Flatten { get; }
    }
}
