namespace Populous.AI.Tactics
{
    /// <summary>Which known enemy building a tactic's wave goes for (<see cref="WaveSpec.Target"/>).</summary>
    public enum WaveTarget : byte
    {
        /// <summary>The most value for the walk (Military's own rule).</summary>
        Value = 0,

        /// <summary>The most exposed: none within tower reach, fewest known soldiers near it; no such building = no wave (raids).</summary>
        Exposed = 1,

        /// <summary>Towers (garrison buildings that are neither housing nor training) score x8.</summary>
        Towers = 2,

        /// <summary>Training buildings score x8.</summary>
        Training = 3,

        /// <summary>The wood cluster nearest the enemy's known base (its woodcutters and carriers); none = no wave.</summary>
        Woodland = 4,

        /// <summary>The enemy's known shaman while no known tower is within <c>ExposedCells</c> of her; else no wave.</summary>
        Shaman = 5,
    }
}
