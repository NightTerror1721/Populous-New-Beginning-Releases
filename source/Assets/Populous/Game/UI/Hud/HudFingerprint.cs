namespace Populous.UI.Hud
{
    /// <summary>
    /// A 64-bit FNV-1a fingerprint built field by field (no allocation): two equal sequences of values give the same number,
    /// a changed value almost surely a different one. Used by <see cref="HudWorld"/> to notice changes of the data it watches.
    /// </summary>
    public struct HudFingerprint
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong _hash;
        private bool _started;

        /// <summary>The fingerprint so far.</summary>
        public ulong Value => _started ? _hash : Offset;

        /// <summary>Adds <paramref name="value"/>.</summary>
        public void Add(long value)
        {
            if (!_started)
            {
                _hash = Offset;
                _started = true;
            }

            ulong v = (ulong)value;
            for (int i = 0; i < 8; i++)
            {
                _hash = (_hash ^ (v & 0xff)) * Prime;
                v >>= 8;
            }
        }

        /// <summary>Adds <paramref name="value"/> as 0 or 1.</summary>
        public void Add(bool value) => Add(value ? 1L : 0L);
    }
}
