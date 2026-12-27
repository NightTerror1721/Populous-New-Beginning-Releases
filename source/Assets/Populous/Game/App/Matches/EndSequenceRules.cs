using System;
using Populous.Audio.Director;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;

namespace Populous.App.Matches
{
    /// <summary>The original's numbers of the end-of-level sequence; a mod may change them.</summary>
    public sealed class EndSequenceRules
    {
        /// <summary>Frames a second the original's frame counters are measured in (the original <c>DrawFrameRateLimit</c>
        /// default 40).</summary>
        public int FramesPerSecond = 40;

        /// <summary>The defeat counter.</summary>
        public int FlashFrames = 20;

        /// <summary>A thunder when the counter &amp; this mask is 0 (in the original: at 16 and at 0).</summary>
        public int ThunderMask = 0xf;

        /// <summary>No flash before this many world updates.</summary>
        public int FlashAfterUpdates = 32;

        /// <summary>Share of the tribe's colour on frames where the counter is odd (the 50 % blend table) and even (solid).</summary>
        public float OddShare = 0.5f, EvenShare = 1f;

        /// <summary>Chance in 16 each frame of a cheer while won.</summary>
        public int CheerChanceOf16 = 8;

        /// <summary>A fixed sound started less than this ago is refused, which spaces the cheers.</summary>
        public int CheerSpacingMs = 250;

        /// <summary>The cheer: id 0x30, the fight bank's crowd roar.</summary>
        public string CheerSound = "original/charge99";

        /// <summary>The defeat thunder: id 0xa2, lightning.</summary>
        public string ThunderSound = "original/sp-lightning";

        /// <summary>The game turns a second the blinks count (12).</summary>
        public int TurnsPerSecond = 12;

        /// <summary>The banner's blink: on and off for this many turns each (blink byte n = 6).</summary>
        public int BannerBlinkTurns = 6;

        /// <summary>The summary's "Press Space Bar" blink.</summary>
        public int PressBlinkTurns = 4;
    }
}
