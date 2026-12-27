using Populous.Simulation.Effects;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A fight's own random stream (plan F11.3, D4, Q4): seeded from the match seed and the fight's serial, so the fight's rolls do
    /// not depend on unrelated systems (as effects, F10). Same distributions as the original's shared generator.
    /// </summary>
    public static class FightRandom
    {
        /// <summary>The stream of fight number <paramref name="serial"/> of the match seeded <paramref name="matchSeed"/>.</summary>
        public static uint Seed(ulong matchSeed, int serial) => EffectRandom.Seed(matchSeed ^ 0xF16A7ACEUL, (ulong)serial);

        /// <summary>The next value of <paramref name="state"/>.</summary>
        public static uint Next(ref uint state)
        {
            state = EffectRandom.Next(state);
            return state;
        }

        /// <summary>A value 0 … <paramref name="max"/> − 1 (0 when <paramref name="max"/> ≤ 1).</summary>
        public static int Below(ref uint state, int max) => max <= 1 ? 0 : (int)((Next(ref state) >> 8) % (uint)max);
    }
}
