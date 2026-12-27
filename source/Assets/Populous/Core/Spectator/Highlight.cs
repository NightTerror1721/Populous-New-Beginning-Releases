using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>One of the match's top moments (plan F19.7 P14): a hotspot at its peak.</summary>
    public struct Highlight
    {
        /// <summary>The hotspot's id.</summary>
        public int Hotspot;

        /// <summary>Its interest kind (catalog index).</summary>
        public int Kind;

        /// <summary>Its main tribe.</summary>
        public TribeId Tribe;

        /// <summary>The other tribe of its feed line, or neutral.</summary>
        public TribeId Other;

        /// <summary>Spell or building of its feed line, or <see cref="InterestEvent.NoDetail"/>.</summary>
        public int Detail;

        /// <summary>Where.</summary>
        public WorldCoord At;

        /// <summary>Its highest score.</summary>
        public int Peak;

        /// <summary>Game tick when it was first seen.</summary>
        public long Tick;
    }
}
