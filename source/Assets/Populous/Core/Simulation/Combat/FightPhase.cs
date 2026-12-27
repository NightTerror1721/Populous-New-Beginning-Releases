namespace Populous.Simulation.Combat
{
    /// <summary>Where a fight is (plan F11.3): the original's pre-fight, then the fight itself.</summary>
    public enum FightPhase : byte
    {
        /// <summary>The two first fighters walk to each other (the original pre-fight).</summary>
        Forming = 0,

        /// <summary>Up to six fighters on a ring around the anchor.</summary>
        Engaged = 1,

        /// <summary>Over: its fighters are released; the record is freed.</summary>
        Ended = 2,
    }
}
