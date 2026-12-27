namespace Populous.UI.Hud
{
    /// <summary>
    /// The version numbers of <see cref="HudDataKind"/> (plan F13 D3): a kind's number grows whenever a new fingerprint of its
    /// data differs from the last one (<see cref="Observe"/>) or it is marked changed (<see cref="Touch"/>). Numbers come from one
    /// serial shared by every kind, never the tick, so a change is seen even when the match restarts at an earlier tick or two
    /// changes land in one tick. 0 = never seen. No allocation.
    /// </summary>
    public sealed class HudStamps
    {
        /// <summary>Number of <see cref="HudDataKind"/> values.</summary>
        public const int KindCount = 9;

        private readonly long[] _versions = new long[KindCount];
        private readonly ulong[] _fingerprints = new ulong[KindCount];
        private readonly bool[] _seen = new bool[KindCount];
        private long _serial;

        /// <summary>The version of <paramref name="kind"/>: 0 before its first observation, then larger after each change.</summary>
        public long Version(HudDataKind kind) => _versions[(int)kind];

        /// <summary>Records the data of <paramref name="kind"/> as <paramref name="fingerprint"/>; moves its version when it differs.</summary>
        /// <returns>True when the version moved.</returns>
        public bool Observe(HudDataKind kind, ulong fingerprint)
        {
            int k = (int)kind;
            if (_seen[k] && _fingerprints[k] == fingerprint)
            {
                return false;
            }

            _seen[k] = true;
            _fingerprints[k] = fingerprint;
            _versions[k] = ++_serial;
            return true;
        }

        /// <summary>Marks <paramref name="kind"/> changed (data known to change through an event, such as the terrain).</summary>
        public void Touch(HudDataKind kind) => _versions[(int)kind] = ++_serial;

        /// <summary>Forgets every fingerprint (a new match): the next observation of each kind moves its version.</summary>
        public void Reset()
        {
            for (int k = 0; k < KindCount; k++)
            {
                _seen[k] = false;
            }
        }
    }
}
