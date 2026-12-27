using System;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// How chimney smoke behaves. View data: the original's values by default, changeable by a mod.
    /// </summary>
    [Serializable]
    public sealed class ChimneySmokeRules
    {
        /// <summary>Frames of the smoke strip (one per turn).</summary>
        public int Frames = 16;

        /// <summary>Sprite frames a second of real time (the 1.5's animation clock; the original: one a drawn frame).</summary>
        public float FramesPerSecond = 30f;

        /// <summary>Most frames one drawn frame advances (the 1.5: 4).</summary>
        public int MaxStepsPerFrame = 4;

        /// <summary>Sprite strip of the full building's steady smoke (subtype 74; frames "smoke-full-00" …).</summary>
        public string FullStrip = "smoke-full";

        /// <summary>Sprite strip of a partly full building's puff (subtype 75).</summary>
        public string PuffStrip = "smoke-puff";

        /// <summary>Turns a puff shows before it hides.</summary>
        public int PuffTurns = 16;

        /// <summary>Chance per hidden turn that a partly full building puffs again, out of <see cref="ChanceOutOf"/>.</summary>
        public int PuffRestartChance = 3;

        /// <summary>Chance, every <see cref="ExtraPuffEveryTurns"/> turns, of an extra puff over a full building's smoke.</summary>
        public int ExtraPuffChance = 2;

        /// <summary>The denominator of the chances (the original's random 0 … 15 or 0 … 31).</summary>
        public int ChanceOutOf = 16;

        /// <summary>The denominator of <see cref="ExtraPuffChance"/>.</summary>
        public int ExtraChanceOutOf = 32;

        /// <summary>Turns between the full building's extra-puff rolls (turn &amp; 7 == 0).</summary>
        public int ExtraPuffEveryTurns = 8;
    }
}
