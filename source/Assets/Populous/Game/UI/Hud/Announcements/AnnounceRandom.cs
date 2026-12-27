namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The announcements' own random numbers: the original's generator (state · 0x24a1 + 0x24df, rotated right 13), but a
    /// presentation copy: the simulation's random numbers are never touched.
    /// </summary>
    public sealed class AnnounceRandom
    {
        private uint _state;

        /// <summary>A generator from a seed.</summary>
        public AnnounceRandom(uint seed)
        {
            _state = seed == 0 ? 1u : seed;
        }

        /// <summary>The next state.</summary>
        public uint Next()
        {
            uint v = unchecked((_state * 0x24a1u) + 0x24dfu);
            _state = (v >> 13) | (v << 19);
            return _state;
        }

        /// <summary>A value in [0, <paramref name="range"/>).</summary>
        public int Below(int range) => range <= 0 ? 0 : (int)(Next() % (uint)range);
    }
}
