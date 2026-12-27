namespace Populous.AI.Tactics
{
    /// <summary>How a tactic run ended.</summary>
    public enum TacticOutcome : byte
    {
        /// <summary>Every step done.</summary>
        Succeeded = 1,

        /// <summary>A wave failed (retreated or lost).</summary>
        Failed = 0,

        /// <summary>Nothing left: a wait ran out or it stopped being possible. Not counted in the statistics.</summary>
        Expired = 2,
    }
}
