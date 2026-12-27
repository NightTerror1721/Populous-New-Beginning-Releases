using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>How a <see cref="MusicSet"/> reacts to the fight level (plan F14.8).</summary>
    public enum MusicModel
    {
        /// <summary>The 1.5: long game tracks one after another, a fight-start / fight trio only around fights.</summary>
        Tracks15,

        /// <summary>The original: a drone, then drum loops by fight level from one bank per match.</summary>
        Drums,
    }
}
