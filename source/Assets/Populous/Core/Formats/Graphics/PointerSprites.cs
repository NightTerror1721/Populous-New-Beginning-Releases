using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The original's sprites of the game pointer, the order icons beside it and the selection's marks, under our names.
    /// </summary>
    public static class PointerSprites
    {
        /// <summary>The bank of the selected count's digits.</summary>
        public const string DigitBank = "font4-0.dat";

        /// <summary>The digit 0 in <see cref="DigitBank"/>; the other nine follow.</summary>
        public const int FirstDigit = 16;

        /// <summary>The pointer arrow in <see cref="SpellUiSprites.PointerBank"/>.</summary>
        public const int Arrow = 14;

        /// <summary>The first arrow with a number, 2; the others follow up to <see cref="LastQueueNumber"/>.</summary>
        public const int FirstQueueArrow = 15;

        /// <summary>The highest number an arrow has.</summary>
        public const int LastQueueNumber = 8;

        /// <summary>The "no" sign over an order that cannot be given (<see cref="SpellUiSprites.HfxBank"/>).</summary>
        public const int Invalid = 589;

        /// <summary>The star of a selected follower (<see cref="SpellUiSprites.HfxBank"/>).</summary>
        public const int Star = 53;

        /// <summary>The first frame of the sparkle where a move order goes (<see cref="SpellUiSprites.HfxBank"/>).</summary>
        public const int FirstSparkle = 1294;

        /// <summary>Its frames.</summary>
        public const int SparkleFrames = 6;

        /// <summary>The darkest and lightest index of the sparkle's ramp.</summary>
        public const int SparkleRampFirst = 34, SparkleRampLast = 47;

        /// <summary>The order icons in <see cref="SpellUiSprites.PointerBank"/>: first sprite and frames.</summary>
        public static readonly IReadOnlyDictionary<string, (int First, int Frames)> Orders = new Dictionary<string, (int, int)>
        {
            ["order-walk"] = (80, 4),
            ["order-attack"] = (84, 6),
            ["order-enter"] = (90, 4),
            ["order-gather-tree"] = (94, 6),
            ["order-build"] = (106, 6),
            ["order-board-balloon"] = (112, 4),
            ["order-board-boat"] = (116, 4),
            ["order-dismantle"] = (120, 6),
            ["order-worship"] = (126, 6),
            ["order-guard"] = (138, 6),
            ["order-gather-pile"] = (148, 4),
        };
    }
}
