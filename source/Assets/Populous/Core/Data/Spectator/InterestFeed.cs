namespace Populous.Data.Spectator
{
    /// <summary>When an interest event writes a line in the spectator's event feed (<c>director.json</c> <c>kinds[].feed</c>).</summary>
    public enum InterestFeed
    {
        /// <summary>Only the event that starts a new hotspot (a battle once, not every blow).</summary>
        New = 0,

        /// <summary>Every event (rare ones: deaths, defeats, spells), still once per <c>feedGapMs</c> for the same line.</summary>
        Always = 1,

        /// <summary>Never.</summary>
        Never = 2,
    }
}
