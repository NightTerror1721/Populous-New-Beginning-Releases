namespace Populous.Data.Generation
{
    /// <summary>
    /// The few draws of one scattered candidate (a tree clump, a wild group, a plant): SplitMix64 from a key that depends on
    /// the map seed, the stage and the candidate's index only (<see cref="StageRandom.Candidate"/>). A value type: no garbage.
    /// </summary>
    public struct CandidateRandom
    {
        private ulong _state;

        /// <summary>The draws of key <paramref name="key"/>.</summary>
        public CandidateRandom(ulong key) => _state = key;

        /// <summary>A raw 32-bit value.</summary>
        public uint NextUInt()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            return (uint)(StageRandom.Mix(_state) >> 32);
        }

        /// <summary>A Q16 fraction in 0 … 1 (exclusive).</summary>
        public int NextFraction() => (int)(NextUInt() >> 16);

        /// <summary>An integer in 0 … <paramref name="maxExclusive"/> − 1 (0 when the range is empty).</summary>
        public int NextInt(int maxExclusive) => maxExclusive <= 0 ? 0 : (int)(((ulong)NextUInt() * (uint)maxExclusive) >> 32);

        /// <summary>A Q16 coordinate in 0 … <paramref name="side"/> cells.</summary>
        public int NextCoordinate(int side) => (int)((long)NextFraction() * side);
    }
}
