using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>
    /// One world look's ambience. Null sounds are silent.
    /// </summary>
    public sealed class AmbienceProfile
    {
        /// <summary>Name, referenced by <see cref="AmbienceRules.Worlds"/>.</summary>
        public string Id = string.Empty;

        /// <summary>Low land loop (0x1d).</summary>
        public string Land;

        /// <summary>Coast loop (0x1e).</summary>
        public string Coast;

        /// <summary>High land loop (0x1f).</summary>
        public string HighLand;

        /// <summary>Sea loop (0x20; world 16: 0xd5).</summary>
        public string Sea;

        /// <summary>World View loop (0x21).</summary>
        public string Space;

        /// <summary>Spot sound while trees are near (0x1c; world 22: 0xc2, world 30: 0xc6).</summary>
        public string Birds;

        /// <summary>Spot sound while the near view is all sea (0x50; none in hell).</summary>
        public string Seagulls;

        /// <summary>Spot sound in World View (0x54).</summary>
        public string SpaceSpot;
    }
}
