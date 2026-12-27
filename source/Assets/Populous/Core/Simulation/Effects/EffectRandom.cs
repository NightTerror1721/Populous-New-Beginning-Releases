namespace Populous.Simulation.Effects
{
    /// <summary>
    /// The per-effect random stream (plan F10, D9): a 32-bit xorshift seeded with the match seed mixed with the effect's id,
    /// so an effect's draws do not depend on how many other effects ran before it.
    /// </summary>
    public static class EffectRandom
    {
        /// <summary>The first state of an instance (never 0).</summary>
        public static uint Seed(ulong matchSeed, ulong entityRaw)
        {
            ulong x = (matchSeed ^ (entityRaw * 0x9E3779B97F4A7C15UL)) + 0x632BE59BD9B4E019UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            x ^= x >> 31;
            uint state = (uint)x ^ (uint)(x >> 32);
            return state == 0 ? 0x9E3779B9u : state;
        }

        /// <summary>The next state (xorshift32).</summary>
        public static uint Next(uint state)
        {
            if (state == 0)
            {
                state = 0x9E3779B9u;
            }

            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }
}
