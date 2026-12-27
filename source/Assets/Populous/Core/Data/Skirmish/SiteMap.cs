using Populous.Core.Identity;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// Level tribe id → seat tribe id (D2): the tribe of the site a seat took becomes that seat's tribe; the tribe of a site
    /// nobody took maps to Neutral (its things are dropped, Q3). Neutral stays Neutral.
    /// </summary>
    internal readonly struct SiteMap
    {
        private readonly byte[] _to;
        private readonly bool[] _dropped;

        public SiteMap(byte[] to, bool[] dropped)
        {
            _to = to;
            _dropped = dropped;
        }

        /// <summary>The new owner of something the level gave <paramref name="levelOwner"/>.</summary>
        public TribeId Map(TribeId levelOwner) => levelOwner.IsNeutral ? TribeId.Neutral : TribeId.FromRaw(_to[levelOwner.Raw]);

        /// <summary>True when <paramref name="levelOwner"/> is a tribe of a site nobody took (its things go).</summary>
        public bool IsDropped(TribeId levelOwner) => !levelOwner.IsNeutral && _dropped[levelOwner.Raw];
    }
}
