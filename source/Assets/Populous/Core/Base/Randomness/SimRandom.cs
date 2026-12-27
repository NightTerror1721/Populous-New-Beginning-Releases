using System;
using Populous.Core.Mathematics;

namespace Populous.Core.Randomness
{
    /// <summary>
    /// Deterministic PCG32 generator: a 64-bit linear congruential state with the XSH-RR output permutation (32 bits).
    /// It is a pure function of its state, so the same seed always gives the same sequence on every machine, and
    /// saving <see cref="GetState"/> is enough to resume it. Not thread-safe: one instance per owner. The simulation
    /// owns its instances; nothing outside it may draw from them, or two runs would diverge.
    /// </summary>
    public sealed class SimRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;

        private ulong _state;
        private ulong _increment;

        /// <summary>
        /// Seeds like the reference <c>pcg32_srandom(seed, stream)</c>. Different <paramref name="stream"/>s give
        /// independent sequences for the same seed (for example one per player or per purpose).
        /// </summary>
        public SimRandom(ulong seed, ulong stream = 0)
        {
            _state = 0;
            _increment = (stream << 1) | 1;
            NextUInt();
            _state = unchecked(_state + seed);
            NextUInt();
        }

        /// <summary>
        /// Resumes from a saved state. Throws <see cref="ArgumentException"/> for <c>default(SimRandomState)</c>, whose even increment
        /// would make a generator that returns 0 forever.
        /// </summary>
        public SimRandom(in SimRandomState state)
        {
            ThrowIfDefault(state);
            _state = state.State;
            _increment = state.Increment;
        }

        /// <summary>The current state, to save it.</summary>
        public SimRandomState GetState() => new SimRandomState(_state, _increment);

        /// <summary>
        /// Jumps to a saved state: the next draws repeat the sequence from that point. Throws <see cref="ArgumentException"/> for <c>default(SimRandomState)</c>, whose even increment
        /// would make a generator that returns 0 forever.
        /// </summary>
        public void SetState(in SimRandomState state)
        {
            ThrowIfDefault(state);
            _state = state.State;
            _increment = state.Increment;
        }

        private static void ThrowIfDefault(in SimRandomState state)
        {
            if ((state.Increment & 1) == 0)
            {
                throw new ArgumentException("A SimRandom state needs an odd increment; default(SimRandomState) is not a valid state.", nameof(state));
            }
        }

        /// <summary>The next 32 random bits.</summary>
        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + _increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return IntMath.RotateRight(xorShifted, rotation);
        }

        /// <summary>
        /// Uniform integer in [0, <paramref name="maxExclusive"/>). A bound ≤ 0 returns 0. Unbiased: Lemire's
        /// multiply-shift with rejection, never <c>% n</c> (which favours small values when n does not divide 2^32).
        /// </summary>
        public int NextInt(int maxExclusive) => maxExclusive <= 0 ? 0 : (int)NextBelow((uint)maxExclusive);

        /// <summary>Uniform integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>); an empty range returns the minimum.</summary>
        public int NextRange(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }
            uint range = unchecked((uint)(maxExclusive - minInclusive));
            return unchecked(minInclusive + (int)NextBelow(range));
        }

        /// <summary>True or false with equal probability (the top bit, the best one of an LCG-based generator).</summary>
        public bool NextBool() => (NextUInt() >> 31) != 0;

        /// <summary>Uniform <see cref="Fixed32"/> in [0, 1): the top 16 bits as the fraction.</summary>
        public Fixed32 NextFraction() => Fixed32.FromRaw((int)(NextUInt() >> 16));

        /// <summary>True with probability <paramref name="percent"/>/100: 0 or less never, 100 or more always.</summary>
        public bool Chance(int percent)
        {
            if (percent <= 0)
            {
                return false;
            }
            return percent >= 100 || NextBelow(100) < (uint)percent;
        }

        // Lemire (2019), "Fast random integer generation in an interval": the high half of a 32×32 product is a
        // uniform value in [0, bound) once the few low halves that would bias it are rejected.
        private uint NextBelow(uint bound)
        {
            ulong product = (ulong)NextUInt() * bound;
            uint low = (uint)product;
            if (low < bound)
            {
                uint threshold = unchecked(0u - bound) % bound;
                while (low < threshold)
                {
                    product = (ulong)NextUInt() * bound;
                    low = (uint)product;
                }
            }
            return (uint)(product >> 32);
        }
    }
}
