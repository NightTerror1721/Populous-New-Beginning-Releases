using System;

namespace Populous.UI.Spells
{
    /// <summary>
    /// The charge bar of a spell button as the original fills it: "odometer" under-bars first, then the main bar on top. With W
    /// the fill's width and cost the spell's mana cost, the unit u is the largest cost / Wᵏ still above W (cost / W when none
    /// is, k the divisions); while u &lt; cost an under-bar of (progress mod u) · W / u is drawn in palette colour c, c
    /// starting at 0xF0 − k, clamped to 0xEF before each bar and one up after it (so the colours climb the gold ramp and the
    /// last ones are 0xEF, gold), u ×= W; last the main bar progress · W / cost in the tribe's colour. Ours: an under-bar that
    /// goes round faster than once every <see cref="MinUnderBarCycleSeconds"/> at the spell's charging rate is left out (it
    /// only flickers); the others keep the original's colours. The main bar and the slowest under-bar (the one right under it,
    /// largest unit) are never left out. No allocation.
    /// </summary>
    public static class SpellChargeBar
    {
        /// <summary>The under-bars' palette colour at most (gold, #fbd75f).</summary>
        public const int FirstUnderColour = 0xEF;

        /// <summary>Most under-bars written.</summary>
        public const int MaxUnderBars = 8;

        /// <summary>The fastest an under-bar may go round and still be drawn, in seconds a round.</summary>
        public const double MinUnderBarCycleSeconds = 0.5;

        /// <summary>
        /// The under-bars of a spell of <paramref name="cost"/> with <paramref name="progress"/> mana toward the next charge, over
        /// a fill <paramref name="width"/> wide: their widths and palette colours, drawn in order; returns how many.
        /// <paramref name="ratePerSecond"/>: how fast the progress rises (0 = unknown, every under-bar drawn); an under-bar of
        /// unit u is left out when u &lt; rate × <see cref="MinUnderBarCycleSeconds"/>, except the last (largest unit), always drawn.
        /// </summary>
        public static int UnderBars(int cost, int progress, int width, Span<int> widths, Span<int> colours, int ratePerSecond = 0)
        {
            if (cost <= 0 || width <= 0)
            {
                return 0;
            }

            progress = Math.Max(0, progress);
            int divisions = 0;
            long unit = cost / width;
            long next = unit;
            while (next > width)
            {
                divisions++;
                unit = next;
                next /= width;
            }

            int colour = 0xF0 - divisions;
            int count = 0;
            double fastest = Math.Max(0, ratePerSecond) * MinUnderBarCycleSeconds;
            for (; unit > 0 && unit < cost && count < widths.Length && count < colours.Length; unit *= width)
            {
                colour = Math.Min(colour, FirstUnderColour);
                bool slowest = unit * width >= cost; // the last under-bar, right under the main bar: always drawn
                if (unit < fastest && !slowest)
                {
                    colour++; // too fast to read: not drawn, the next ones keep their colours
                    continue;
                }

                widths[count] = (int)Math.Min(width, (progress % unit) * width / unit);
                colours[count] = colour;
                count++;
                colour++;
            }

            return count;
        }

        /// <summary>The main bar's width: progress · W / cost, at most W (W when the cost is 0).</summary>
        public static int MainWidth(int cost, int progress, int width) =>
            cost <= 0 ? width : (int)Math.Min(width, Math.Max(0L, (long)progress * width / cost));
    }
}
