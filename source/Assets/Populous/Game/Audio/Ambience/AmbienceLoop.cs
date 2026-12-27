using System;

namespace Populous.Audio.Ambience
{
    /// <summary>The ambience loops (plan F14.7): the order of <see cref="AmbienceWeights"/>' weights.</summary>
    public enum AmbienceLoop
    {
        /// <summary>Low land.</summary>
        Land = 0,

        /// <summary>Coast (sea and land mixed).</summary>
        Coast = 1,

        /// <summary>High land.</summary>
        HighLand = 2,

        /// <summary>Sea.</summary>
        Sea = 3,

        /// <summary>World View.</summary>
        Space = 4,
    }
}
