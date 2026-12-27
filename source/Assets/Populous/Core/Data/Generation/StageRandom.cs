using System;
using Populous.Core.Randomness;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The random stream of one generator stage (plan F19.6 §3.3): seeded from the map seed and the stage name, so a stage
    /// never shifts another (changing trees never moves mountains). Wraps <see cref="SimRandom"/>.
    /// </summary>
    public sealed class StageRandom
    {
        private readonly SimRandom _random;
        private readonly ulong _key;

        /// <summary>The stream named <paramref name="stage"/> of the map seed <paramref name="seed"/>.</summary>
        public StageRandom(ulong seed, string stage)
        {
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }

            ulong name = Fnv(stage);
            _random = new SimRandom(seed ^ name, name);
            _key = Mix(seed ^ name);
        }

        /// <summary>
        /// The draws of candidate <paramref name="index"/> of this stage: from the seed and the index only, not from the
        /// stream's position, so a candidate refused (a steeper slope) or a count changed (trees %) moves no other one.
        /// </summary>
        public CandidateRandom Candidate(long index) => new CandidateRandom(Mix(_key ^ Mix(unchecked((ulong)index + 0x632BE59BD9B4E019UL))));

        /// <summary>A Q16 fraction in 0 … 1 (exclusive).</summary>
        public int NextFraction() => (int)(_random.NextUInt() >> 16);

        /// <summary>A Q16 value in −1 … 1.</summary>
        public int NextSigned() => (int)(_random.NextUInt() >> 15) - Fx.One;

        /// <summary>An integer in 0 … <paramref name="maxExclusive"/> − 1.</summary>
        public int NextInt(int maxExclusive) => _random.NextInt(maxExclusive);

        /// <summary>A raw 32-bit value.</summary>
        public uint NextUInt() => _random.NextUInt();

        /// <summary>A Q16 coordinate in 0 … <paramref name="side"/> cells.</summary>
        public int NextCoordinate(int side) => (int)(((long)NextFraction() * side));

        /// <summary>The splitmix64 finaliser of <paramref name="value"/> (mixes every bit into every other).</summary>
        public static ulong Mix(ulong value)
        {
            unchecked
            {
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }

        /// <summary>FNV-1a 64 of a stage name (stable across runtimes, unlike string.GetHashCode).</summary>
        public static ulong Fnv(string text)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash = unchecked(hash * 1099511628211UL);
            }

            return hash;
        }
    }
}
