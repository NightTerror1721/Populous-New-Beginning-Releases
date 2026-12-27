namespace Populous.Spectator
{
    /// <summary>Integer exponential fade: a value halves every half-life (no floats, ARCHITECTURE determinism rules).</summary>
    internal static class HalfLife
    {
        // 2^(-i/16) × 65536, i = 0 … 16.
        private static readonly int[] Steps =
        {
            65536, 62757, 60097, 57549, 55109, 52773, 50535, 48393, 46341, 44376, 42495, 40693, 38968, 37316, 35734, 34219, 32768,
        };

        /// <summary><paramref name="value"/> × 2^(−<paramref name="elapsedMs"/> / <paramref name="halfLifeMs"/>); 0 half-life keeps it.</summary>
        public static long Decay(long value, long elapsedMs, int halfLifeMs)
        {
            if (halfLifeMs <= 0 || elapsedMs <= 0 || value <= 0)
            {
                return value;
            }

            long q = elapsedMs * 65536 / halfLifeMs; // half-lives × 65536 (a 16 ms frame on 6 s still counts to 0.4 %)
            long whole = q >> 16;
            if (whole >= 48)
            {
                return 0;
            }

            value >>= (int)whole;
            int frac = (int)(q & 65535); // 16 steps of 4096
            int i = frac >> 12;
            int t = frac & 4095;
            long factor = Steps[i] + ((long)(Steps[i + 1] - Steps[i]) * t >> 12);
            return value * factor >> 16;
        }
    }
}
