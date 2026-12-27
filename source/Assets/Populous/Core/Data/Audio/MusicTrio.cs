using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>A 1.5 fight trio: <c>FIGHT_START</c> and <c>FIGHT</c> of one number (sounds.txt categories 3 and 4).</summary>
    public sealed class MusicTrio
    {
        /// <summary>Played at fight level 1 (looped) and once when the fight ends.</summary>
        public string Start;

        /// <summary>Played at fight level 2 (looped).</summary>
        public string Fight;
    }
}
