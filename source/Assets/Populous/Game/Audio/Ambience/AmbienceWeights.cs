using System;

namespace Populous.Audio.Ambience
{
    /// <summary>The loops' weights, 0 … 255. Pure.</summary>
    public static class AmbienceWeights
    {
        /// <summary>Number of loops.</summary>
        public const int Count = 5;

        /// <summary>
        /// Fills <paramref name="weights"/> (<see cref="Count"/>): land L·256/T, coast S − |S − L| + L (= 2·min(S, L), not divided by T, so
        /// loud where sea and land mix; at most 255), high land H·256/T, sea S·256/T, all 0 with no cells; in World View only space, 255.
        /// </summary>
        public static void Compute(in AmbienceCounts c, bool worldView, Span<int> weights)
        {
            weights.Slice(0, Count).Clear();
            if (worldView)
            {
                weights[(int)AmbienceLoop.Space] = 255;
                return;
            }

            if (c.Total <= 0)
            {
                return;
            }

            weights[(int)AmbienceLoop.Land] = Math.Min(255, (c.Low << 8) / c.Total);
            weights[(int)AmbienceLoop.Coast] = Math.Min(255, c.Sea - Math.Abs(c.Sea - c.Low) + c.Low);
            weights[(int)AmbienceLoop.HighLand] = Math.Min(255, (c.High << 8) / c.Total);
            weights[(int)AmbienceLoop.Sea] = Math.Min(255, (c.Sea << 8) / c.Total);
        }

        /// <summary>
        /// Keeps the <paramref name="top"/> largest weights and zeroes the rest (the original sorts and starts the first 3 with
        /// a weight); ties keep the earlier loop.
        /// </summary>
        public static void KeepTop(Span<int> weights, int top)
        {
            Span<bool> keep = stackalloc bool[Count];
            for (int n = 0; n < top; n++)
            {
                int best = -1;
                for (int i = 0; i < Count; i++)
                {
                    if (!keep[i] && weights[i] > 0 && (best < 0 || weights[i] > weights[best]))
                    {
                        best = i;
                    }
                }

                if (best < 0)
                {
                    break;
                }

                keep[best] = true;
            }

            for (int i = 0; i < Count; i++)
            {
                if (!keep[i])
                {
                    weights[i] = 0;
                }
            }
        }
    }
}
