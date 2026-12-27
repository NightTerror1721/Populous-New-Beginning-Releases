namespace Populous.Audio.Director
{
    /// <summary>
    /// The audio's own random numbers (D6: never the match RNG; the original drew from game stream 1). xorshift32.
    /// </summary>
    public struct CosmeticRandom
    {
        private uint _state;

        /// <summary>A generator from <paramref name="seed"/> (0 is replaced).</summary>
        public CosmeticRandom(uint seed) => _state = seed == 0 ? 0x9e3779b9u : seed;

        /// <summary>0 … <paramref name="count"/> − 1 (0 when count ≤ 1).</summary>
        public int Next(int count)
        {
            uint x = _state == 0 ? 0x9e3779b9u : _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return count <= 1 ? 0 : (int)(x % (uint)count);
        }
    }
}
